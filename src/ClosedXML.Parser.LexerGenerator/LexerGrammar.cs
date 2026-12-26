using System.Globalization;

namespace ClosedXML.Parser.LexerGenerator;

/// <summary>
/// The rules of an ANTLR lexer grammar. The reader knows only the syntax that <c>FormulaLexer.g4</c> uses. It throws for other
/// syntax, e.g. <c>~</c>, a not greedy repetition or a lexer command.
/// </summary>
public sealed class LexerGrammar
{
    private const string A1Section = "/* -------------------------- Local A1 References -------------------------- */";
    private const string R1C1Section = "/* -------------------------- Local R1C1 References -------------------------- */";
    private const string ColumnSheetRange = "| A1_RELATIVE_COLUMN ':' SHEET_NAME\n";

    private readonly Dictionary<string, LexerExpression> _rules = new();
    private readonly List<string> _tokens = [];

    private LexerGrammar()
    {
    }

    /// <summary>
    /// The names of the tokens in the order of the grammar. If two tokens have the same length, the first token has priority.
    /// </summary>
    public IReadOnlyList<string> Tokens => _tokens;

    /// <summary>
    /// The expression of a token or of a fragment.
    /// </summary>
    public LexerExpression this[string name] => _rules.TryGetValue(name, out var expression)
        ? expression
        : throw new FormatException($"The grammar has no rule '{name}'.");

    /// <summary>
    /// Read the grammar for the A1 references.
    /// </summary>
    public static LexerGrammar ReadA1(string text) => Read(text);

    /// <summary>
    /// Read the grammar for the R1C1 references. The grammar has both sections of references, and the R1C1 section is a comment.
    /// The method makes the A1 section a comment, and it reads the R1C1 section.
    /// </summary>
    /// <remarks>
    /// The method also removes the range of sheets that starts with the name of a column, e.g. <c>JAN:Sheet!</c>. In R1C1, the text
    /// <c>JAN</c> is a name and the parser reads the range of sheets.
    /// </remarks>
    public static LexerGrammar ReadR1C1(string text)
    {
        text = text.ReplaceLineEndings("\n");

        // Each replacement keeps the line breaks, because an error has the number of the line.
        text = ReplaceOnce(text, R1C1Section + "\n/*\n", "*/\n\n");
        text = ReplaceOnce(text, A1Section + "\n", "/*\n");
        return Read(ReplaceOnce(text, ColumnSheetRange, "\n"));

        static string ReplaceOnce(string text, string oldText, string newText)
        {
            var index = text.IndexOf(oldText, StringComparison.Ordinal);
            if (index < 0 || text.IndexOf(oldText, index + 1, StringComparison.Ordinal) >= 0)
                throw new FormatException($"The grammar must have the text '{oldText.TrimEnd()}' one time.");

            return text[..index] + newText + text[(index + oldText.Length)..];
        }
    }

    private static LexerGrammar Read(string text)
    {
        var reader = new Reader(text);
        var grammar = new LexerGrammar();
        reader.Expect("lexer");
        reader.Expect("grammar");
        reader.ReadName();
        reader.Expect(";");
        while (!reader.IsAtEnd)
        {
            var isFragment = reader.TryRead("fragment");
            var name = reader.ReadName();
            reader.Expect(":");
            if (!grammar._rules.TryAdd(name, reader.ReadAlternatives()))
                throw new FormatException($"The grammar has two rules '{name}'.");

            reader.Expect(";");
            if (!isFragment)
                grammar._tokens.Add(name);
        }

        return grammar;
    }

    private sealed class Reader
    {
        private readonly string _text;
        private int _index;

        internal Reader(string text)
        {
            _text = text;
            SkipSpace();
        }

        internal bool IsAtEnd => _index == _text.Length;

        internal LexerExpression ReadAlternatives()
        {
            var items = new List<LexerExpression> { ReadSequence() };
            while (TryRead("|"))
                items.Add(ReadSequence());

            return items.Count == 1 ? items[0] : new LexerExpression.Alternatives(items);
        }

        private LexerExpression ReadSequence()
        {
            var items = new List<LexerExpression>();
            while (!IsAtEnd && _text[_index] is not ('|' or ')' or ';'))
                items.Add(ReadRepetition());

            // An empty alternative is valid in ANTLR, but the grammar uses '?'.
            return items.Count switch
            {
                0 => throw Error("an expression"),
                1 => items[0],
                _ => new LexerExpression.Sequence(items)
            };
        }

        private LexerExpression ReadRepetition()
        {
            var item = ReadItem();
            LexerExpression result;
            if (TryRead("?"))
                result = new LexerExpression.Repetition(item, CanBeMissing: true, CanRepeat: false);
            else if (TryRead("*"))
                result = new LexerExpression.Repetition(item, CanBeMissing: true, CanRepeat: true);
            else if (TryRead("+"))
                result = new LexerExpression.Repetition(item, CanBeMissing: false, CanRepeat: true);
            else
                return item;

            // The token is the longest match. A repetition that is not greedy, e.g. '*?', has a different match.
            return !IsAtEnd && _text[_index] is '?' or '*' or '+' ? throw Error("a greedy repetition") : result;
        }

        private LexerExpression ReadItem()
        {
            switch (IsAtEnd ? '\0' : _text[_index])
            {
                case '(':
                    Expect("(");
                    var alternatives = ReadAlternatives();
                    Expect(")");
                    return alternatives;
                case '[':
                    return ReadSet();
                case '\'':
                    var codePoints = ReadLiteral();
                    if (TryRead(".."))
                    {
                        var last = !IsAtEnd && _text[_index] == '\'' ? ReadLiteral() : throw Error("a character");
                        return codePoints.Count == 1 && last.Count == 1 && codePoints[0] <= last[0]
                            ? CreateRange(codePoints[0], last[0])
                            : throw Error("a range of two characters");
                    }

                    var characters = codePoints.ConvertAll(codePoint => CreateRange(codePoint, codePoint));
                    return characters.Count == 1 ? characters[0] : new LexerExpression.Sequence(characters);
                default:
                    return new LexerExpression.RuleReference(ReadName());
            }
        }

        private static LexerExpression CreateRange(int first, int last) => new LexerExpression.CodePoints([(first, last)]);

        private LexerExpression ReadSet()
        {
            ++_index;
            var ranges = new List<(int, int)>();
            while (Peek() != ']')
            {
                var first = ReadCodePoint();
                var last = first;
                if (Peek() == '-')
                {
                    ++_index;
                    last = Peek() != ']' ? ReadCodePoint() : throw Error("the last character of a range");
                    if (last < first)
                        throw Error("a range of two characters");
                }

                ranges.Add((first, last));
            }

            if (ranges.Count == 0)
                throw Error("a character");

            ++_index;
            SkipSpace();
            return new LexerExpression.CodePoints(ranges);
        }

        private List<int> ReadLiteral()
        {
            ++_index;
            var codePoints = new List<int>();
            while (Peek() != '\'')
                codePoints.Add(ReadCodePoint());

            if (codePoints.Count == 0)
                throw Error("a character");

            ++_index;
            SkipSpace();
            return codePoints;
        }

        private int ReadCodePoint()
        {
            if (Peek() != '\\')
            {
                var codePoint = char.ConvertToUtf32(_text, _index);
                _index += codePoint > char.MaxValue ? 2 : 1;
                return codePoint;
            }

            ++_index;
            var escaped = Peek();
            ++_index;
            switch (escaped)
            {
                case 'u' when Peek() == '{':
                    var end = _text.IndexOf('}', _index);
                    return end > 0 ? ReadHex(_index + 1, end, end + 1) : throw Error("'}'");
                case 'u':
                    return _index + 4 <= _text.Length ? ReadHex(_index, _index + 4, _index + 4) : throw Error("four digits");
                case '\\' or '\'' or ']' or '-':
                    return escaped;
                default:
                    throw Error("a known escape");
            }
        }

        private int ReadHex(int start, int end, int next)
        {
            if (!int.TryParse(_text.AsSpan(start, end - start), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var codePoint))
                throw Error("a hexadecimal number");

            if (codePoint is < 0 or > 0x10FFFF)
                throw Error("a code point");

            _index = next;
            return codePoint;
        }

        internal string ReadName()
        {
            var start = _index;
            while (!IsAtEnd && (char.IsAsciiLetterOrDigit(_text[_index]) || _text[_index] == '_'))
                ++_index;

            if (_index == start)
                throw Error("a name");

            var name = _text[start.._index];
            SkipSpace();
            return name;
        }

        internal void Expect(string text)
        {
            if (!TryRead(text))
                throw Error($"'{text}'");
        }

        internal bool TryRead(string text)
        {
            if (string.CompareOrdinal(_text, _index, text, 0, text.Length) != 0)
                return false;

            _index += text.Length;
            SkipSpace();
            return true;
        }

        private char Peek() => IsAtEnd ? throw Error("more text") : _text[_index];

        /// <summary>
        /// Skip the white space and the comments between the elements of the grammar.
        /// </summary>
        private void SkipSpace()
        {
            while (!IsAtEnd)
            {
                if (char.IsWhiteSpace(_text[_index]))
                    ++_index;
                else if (string.CompareOrdinal(_text, _index, "//", 0, 2) == 0)
                    SkipComment("\n", canEndWithText: true);
                else if (string.CompareOrdinal(_text, _index, "/*", 0, 2) == 0)
                    SkipComment("*/", canEndWithText: false);
                else
                    return;
            }
        }

        private void SkipComment(string end, bool canEndWithText)
        {
            var endIndex = _text.IndexOf(end, _index + 2, StringComparison.Ordinal);
            if (endIndex < 0 && !canEndWithText)
                throw Error($"'{end}'");

            _index = endIndex < 0 ? _text.Length : endIndex + end.Length;
        }

        private FormatException Error(string expected)
        {
            var line = _text.AsSpan(0, Math.Min(_index, _text.Length)).Count('\n') + 1;
            return new FormatException($"Line {line} of the grammar must have {expected}.");
        }
    }
}
