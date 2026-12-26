namespace ClosedXML.Parser.LexerGenerator;

/// <summary>
/// The smallest deterministic finite automaton (DFA) of a lexer grammar. The state 0 is the start.
/// </summary>
public sealed class LexerAutomaton
{
    /// <summary>
    /// The value of <see cref="State.Token"/> for a state that is not the end of a token.
    /// </summary>
    public const int NoToken = -1;

    private const int CodePointCount = 0x110000;

    private LexerAutomaton(IReadOnlyList<State> states)
    {
        States = states;
    }

    public IReadOnlyList<State> States { get; }

    public static LexerAutomaton Create(LexerGrammar grammar)
    {
        var automaton = new NondeterministicAutomaton(grammar);
        var classes = automaton.GetCharacterClasses();
        var (transitions, tokens) = GetSubsets(automaton, classes);

        // The lexer cannot continue after an empty token.
        if (tokens[0] != NoToken)
            throw new FormatException($"The token '{grammar.Tokens[tokens[0]]}' can be an empty text.");

        return new LexerAutomaton(GetSmallestStates(transitions, tokens, classes));
    }

    /// <summary>
    /// Make the deterministic states. Each state is a set of states of the <paramref name="automaton"/>.
    /// </summary>
    /// <returns>The target state for each state and class of characters, and the token of each state.</returns>
    private static (List<int[]> Transitions, List<int> Tokens) GetSubsets(NondeterministicAutomaton automaton, int[] classes)
    {
        var numbers = new Dictionary<string, int>();
        var subsets = new List<int[]>();
        var transitions = new List<int[]>();
        var tokens = new List<int>();
        GetNumber([automaton.Start]);
        for (var state = 0; state < subsets.Count; ++state)
        {
            var targets = new List<int>?[classes.Length];
            foreach (var item in subsets[state])
            {
                if (automaton.Transitions[item] is not { } transition)
                    continue;

                foreach (var (first, last) in transition.Ranges)
                {
                    for (var i = Array.BinarySearch(classes, first); i < classes.Length && classes[i] <= last; ++i)
                        (targets[i] ??= []).Add(transition.Target);
                }
            }

            transitions.Add(Array.ConvertAll(targets, target => target is null ? -1 : GetNumber(target)));
        }

        return (transitions, tokens);

        int GetNumber(List<int> items)
        {
            var subset = automaton.GetReachable(items);
            var key = string.Join(',', subset);
            if (!numbers.TryGetValue(key, out var number))
            {
                number = subsets.Count;
                numbers.Add(key, number);
                subsets.Add(subset);
                tokens.Add(subset.Select(item => automaton.Tokens[item]).Where(token => token != NoToken).DefaultIfEmpty(NoToken).Min());
            }

            return number;
        }
    }

    /// <summary>
    /// Join the states that accept the same texts. The method starts with one group for each token. It divides the groups until
    /// all states of a group have transitions to the same groups.
    /// </summary>
    private static List<State> GetSmallestStates(List<int[]> transitions, List<int> tokens, int[] classes)
    {
        var groups = tokens.ToArray();
        var groupCount = groups.Distinct().Count();
        while (true)
        {
            var numbers = new Dictionary<string, int>();
            var newGroups = new int[groups.Length];
            for (var state = 0; state < newGroups.Length; ++state)
            {
                var key = groups[state] + ":" + string.Join(',', transitions[state].Select(target => target < 0 ? "" : groups[target].ToString()));
                if (!numbers.TryGetValue(key, out newGroups[state]))
                    numbers.Add(key, newGroups[state] = numbers.Count);
            }

            groups = newGroups;
            if (numbers.Count == groupCount)
                break;

            groupCount = numbers.Count;
        }

        // The numbers of the states are in the order of the first use, so the same grammar always has the same result.
        var result = new List<State>();
        var firstStates = new List<int> { 0 };
        var stateNumbers = new Dictionary<int, int> { { groups[0], 0 } };
        for (var i = 0; i < firstStates.Count; ++i)
        {
            var targets = transitions[firstStates[i]];
            var stateTransitions = new List<(int First, int Last, int Target)>();
            for (var classIndex = 0; classIndex < classes.Length; ++classIndex)
            {
                if (targets[classIndex] < 0)
                    continue;

                if (!stateNumbers.TryGetValue(groups[targets[classIndex]], out var target))
                {
                    target = firstStates.Count;
                    stateNumbers.Add(groups[targets[classIndex]], target);
                    firstStates.Add(targets[classIndex]);
                }

                var first = classes[classIndex];
                var last = (classIndex + 1 < classes.Length ? classes[classIndex + 1] : CodePointCount) - 1;
                if (stateTransitions.Count > 0 && stateTransitions[^1].Last == first - 1 && stateTransitions[^1].Target == target)
                    stateTransitions[^1] = stateTransitions[^1] with { Last = last };
                else
                    stateTransitions.Add((first, last, target));
            }

            result.Add(new State(tokens[firstStates[i]], stateTransitions));
        }

        return result;
    }

    /// <summary>
    /// A state of the automaton.
    /// </summary>
    /// <param name="Token">The index of the token that ends in this state, or <see cref="NoToken"/>.</param>
    /// <param name="Transitions">The ranges of the code points and their target states. The ranges are in ascending order.</param>
    public sealed record State(int Token, IReadOnlyList<(int First, int Last, int Target)> Transitions);

    /// <summary>
    /// An automaton with one state for each position in the grammar. A state has one transition with characters at most, and any
    /// number of transitions without a character.
    /// </summary>
    private sealed class NondeterministicAutomaton
    {
        private readonly LexerGrammar _grammar;
        private readonly List<List<int>> _emptyTransitions = [];
        private readonly HashSet<string> _openRules = [];

        internal NondeterministicAutomaton(LexerGrammar grammar)
        {
            _grammar = grammar;
            Start = AddState();
            for (var token = 0; token < grammar.Tokens.Count; ++token)
            {
                var end = Add(new LexerExpression.RuleReference(grammar.Tokens[token]), Start);
                Tokens[end] = token;
            }
        }

        internal int Start { get; }

        internal List<(IReadOnlyList<(int First, int Last)> Ranges, int Target)?> Transitions { get; } = [];

        internal List<int> Tokens { get; } = [];

        /// <summary>
        /// Get the first code points of the classes of characters. The grammar treats all characters of a class in the same way.
        /// </summary>
        internal int[] GetCharacterClasses()
        {
            var starts = new SortedSet<int> { 0 };
            foreach (var transition in Transitions)
            {
                foreach (var (first, last) in transition?.Ranges ?? [])
                {
                    starts.Add(first);
                    if (last + 1 < CodePointCount)
                        starts.Add(last + 1);
                }
            }

            return starts.ToArray();
        }

        /// <summary>
        /// Get the states that the automaton can reach from the <paramref name="states"/> without a character. The result is in
        /// ascending order.
        /// </summary>
        internal int[] GetReachable(List<int> states)
        {
            var result = new SortedSet<int>(states);
            var queue = new Queue<int>(result);
            while (queue.TryDequeue(out var state))
            {
                foreach (var target in _emptyTransitions[state])
                {
                    if (result.Add(target))
                        queue.Enqueue(target);
                }
            }

            return result.ToArray();
        }

        /// <summary>
        /// Add the states of an expression.
        /// </summary>
        /// <returns>The state after the expression.</returns>
        private int Add(LexerExpression expression, int start)
        {
            // The expression can go back to its first state, so this state must not be a part of the expression before it.
            var first = AddState();
            _emptyTransitions[start].Add(first);
            var end = AddState();
            switch (expression)
            {
                case LexerExpression.CodePoints codePoints:
                    Transitions[first] = (codePoints.Ranges, end);
                    break;
                case LexerExpression.Sequence sequence:
                    _emptyTransitions[sequence.Items.Aggregate(first, (state, item) => Add(item, state))].Add(end);
                    break;
                case LexerExpression.Alternatives alternatives:
                    foreach (var item in alternatives.Items)
                        _emptyTransitions[Add(item, first)].Add(end);

                    break;
                case LexerExpression.Repetition repetition:
                    var itemEnd = Add(repetition.Item, first);
                    _emptyTransitions[itemEnd].Add(end);
                    if (repetition.CanBeMissing)
                        _emptyTransitions[first].Add(end);

                    if (repetition.CanRepeat)
                        _emptyTransitions[itemEnd].Add(first);

                    break;
                case LexerExpression.RuleReference reference:
                    // A finite automaton cannot count the levels of a rule that uses itself.
                    if (!_openRules.Add(reference.Name))
                        throw new FormatException($"The rule '{reference.Name}' uses itself.");

                    _emptyTransitions[Add(_grammar[reference.Name], first)].Add(end);
                    _openRules.Remove(reference.Name);
                    break;
            }

            return end;
        }

        private int AddState()
        {
            _emptyTransitions.Add([]);
            Transitions.Add(null);
            Tokens.Add(NoToken);
            return Tokens.Count - 1;
        }
    }
}
