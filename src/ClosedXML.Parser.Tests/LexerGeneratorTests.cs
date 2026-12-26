using ClosedXML.Parser.LexerGenerator;
using ClosedXML.Parser.Rolex;

namespace ClosedXML.Parser.Tests;

public class LexerGeneratorTests
{
    private const string DataDirectory = "./data/lexer";

    [Fact]
    [Trait("Issue", "56")]
    public async Task The_lexer_tables_are_the_output_of_the_generator()
    {
        var files = Program.Generate(await File.ReadAllTextAsync(Path.Combine(DataDirectory, "FormulaLexer.g4"))).ToList();

        Assert.Equal(["RolexA1Dfa.cs", "RolexR1C1Dfa.cs"], files.Select(file => file.FileName));
        foreach (var (fileName, content) in files)
            Assert.Equal(await File.ReadAllTextAsync(Path.Combine(DataDirectory, fileName)), content, ignoreLineEndingDifferences: true);
    }

    [Fact]
    public void Token_is_the_longest_match_and_the_first_rule_has_priority()
    {
        const string grammar = """
            lexer grammar G;
            KEYWORD : 'if' | 'else' ;
            /* A comment ; with 'text' */
            NAME : LETTER ( LETTER | '0' .. '9' )* ; // The last comment
            ASSIGN : ':=' ;
            fragment LETTER : [a-z_] ;
            NUMBER : [0-9]+ ('.' [0-9]+)? ;
            """;

        Assert.Equal((0, 2), GetToken(grammar, "if"));
        Assert.Equal((1, 3), GetToken(grammar, "if1"));
        Assert.Equal((1, 1), GetToken(grammar, "e"));
        Assert.Equal((1, 3), GetToken(grammar, "_a9 b"));
        Assert.Equal((2, 2), GetToken(grammar, ":=a"));
        Assert.Equal((-1, 0), GetToken(grammar, ":"));
        Assert.Equal((3, 2), GetToken(grammar, "12."));
        Assert.Equal((3, 4), GetToken(grammar, "12.5.6"));
        Assert.Equal((-1, 0), GetToken(grammar, "A"));
    }

    [Theory]
    [InlineData(@"T : '\u0041' ;", "A", 1)]
    [InlineData(@"T : '\u{1F600}' ;", "\U0001F600", 1)]
    [InlineData(@"T : '😀' ;", "\U0001F600", 1)]
    [InlineData(@"T : '\\' '\'' ;", @"\'", 2)]
    [InlineData(@"T : [\]\-\\a]+ ;", @"a]-\", 4)]
    [InlineData(@"T : ('a' | ('b' 'c'?)+) 'd' ;", "bcbd", 4)]
    [InlineData(@"T : ('a'+)* 'b' ;", "aab", 3)]
    [InlineData(@"T : [\u{10FFFF}] ;", "\U0010FFFF", 1)]
    public void Read_the_syntax_of_an_expression(string rule, string text, int length)
    {
        Assert.Equal((0, length), GetToken("lexer grammar G; " + rule, text));
    }

    [Fact]
    public void Automaton_has_one_state_for_all_equal_ends()
    {
        // The start, one state after 'a' or 'b', and one state after 'c'.
        Assert.Equal(3, CreateAutomaton("lexer grammar G; T : 'ac' | 'bc' ;").States.Count);
        Assert.Equal(5, CreateAutomaton("lexer grammar G; T : 'ac' ; U : 'bc' ;").States.Count);
    }

    [Theory]
    [InlineData("T : 'a'", "Line 2 of the grammar must have ';'.")]
    [InlineData("T : ;", "Line 2 of the grammar must have an expression.")]
    [InlineData("T : 'a' | ;", "Line 2 of the grammar must have an expression.")]
    [InlineData("T : 'a", "Line 2 of the grammar must have more text.")]
    [InlineData("T : '' ;", "Line 2 of the grammar must have a character.")]
    [InlineData("T : 'a' .. ;", "Line 2 of the grammar must have a character.")]
    [InlineData("T : 'ab' .. 'c' ;", "Line 2 of the grammar must have a range of two characters.")]
    [InlineData("T : 'c' .. 'a' ;", "Line 2 of the grammar must have a range of two characters.")]
    [InlineData("T : [] ;", "Line 2 of the grammar must have a character.")]
    [InlineData("T : [a-] ;", "Line 2 of the grammar must have the last character of a range.")]
    [InlineData("T : [z-a] ;", "Line 2 of the grammar must have a range of two characters.")]
    [InlineData("T : 'a'*? ;", "Line 2 of the grammar must have a greedy repetition.")]
    [InlineData("T : ~'a' ;", "Line 2 of the grammar must have a name.")]
    [InlineData("T : . ;", "Line 2 of the grammar must have a name.")]
    [InlineData("T : 'a' -> skip ;", "Line 2 of the grammar must have a name.")]
    [InlineData(@"T : '\n' ;", "Line 2 of the grammar must have a known escape.")]
    [InlineData(@"T : '\u12", "Line 2 of the grammar must have four digits.")]
    [InlineData(@"T : '\u12x4' ;", "Line 2 of the grammar must have a hexadecimal number.")]
    [InlineData(@"T : '\u{12' ;", "Line 2 of the grammar must have '}'.")]
    [InlineData(@"T : '\u{110000}' ;", "Line 2 of the grammar must have a code point.")]
    [InlineData("T : 'a' ; /* U : 'b' ;", "Line 2 of the grammar must have '*/'.")]
    [InlineData("T : U ;", "The grammar has no rule 'U'.")]
    [InlineData("T : 'a' ; T : 'b' ;", "The grammar has two rules 'T'.")]
    [InlineData("T : 'a' T? ;", "The rule 'T' uses itself.")]
    [InlineData("T : 'a'? ;", "The token 'T' can be an empty text.")]
    public void Unknown_syntax_is_an_error(string rule, string message)
    {
        var ex = Assert.Throws<FormatException>(() => CreateAutomaton("lexer grammar G;\n" + rule));

        Assert.Equal(message, ex.Message);
    }

    [Fact]
    public void Grammar_must_have_the_section_of_r1c1_references()
    {
        var ex = Assert.Throws<FormatException>(() => LexerGrammar.ReadR1C1("lexer grammar G; T : 'a' ;"));

        Assert.StartsWith("The grammar must have the text '/* -------------------------- Local R1C1 References", ex.Message);
    }

    [Fact]
    public async Task Sections_must_have_the_same_tokens()
    {
        const string a1Section = "/* -------------------------- Local A1 References -------------------------- */";
        var grammar = await File.ReadAllTextAsync(Path.Combine(DataDirectory, "FormulaLexer.g4"));
        var otherGrammar = grammar.Replace(a1Section, a1Section + "\nNEW : 'new' ;");

        var ex = Assert.Throws<FormatException>(() => Program.Generate(otherGrammar).ToList());

        Assert.Equal("The sections of the A1 and R1C1 references must have the same tokens in the same order.", ex.Message);
    }

    [Fact]
    public async Task Program_needs_the_directory_of_the_repository()
    {
        Assert.Equal(1, await Program.Main([]));
        Assert.Equal(1, await Program.Main([DataDirectory]));
    }

    [Fact]
    public async Task Error_of_the_r1c1_section_has_the_line_of_the_file()
    {
        var lines = await File.ReadAllLinesAsync(Path.Combine(DataDirectory, "FormulaLexer.g4"));
        var index = Array.FindIndex(lines, line => line.Contains(": C COLUMN_ABSOLUTE_DIGIT_SEQUENCE"));
        lines[index] = lines[index].Replace(": C", ": ~C");
        var grammar = string.Join('\n', lines);

        _ = LexerGrammar.ReadA1(grammar);
        var ex = Assert.Throws<FormatException>(() => LexerGrammar.ReadR1C1(grammar));

        Assert.Equal($"Line {index + 1} of the grammar must have a name.", ex.Message);
        await WithRepository(async root =>
        {
            await File.WriteAllTextAsync(Path.Combine(root, "src/ClosedXML.ANTLR/FormulaLexer.g4"), grammar);

            Assert.Equal(1, await Program.Main([root]));
            Assert.Empty(Directory.GetFiles(Path.Combine(root, "src/ClosedXML.Parser/Rolex")));
        });
    }

    [Fact]
    public Task Generator_can_be_cancelled()
    {
        return WithRepository(root => Assert.ThrowsAnyAsync<OperationCanceledException>(() => Program.RunAsync([root], new CancellationToken(canceled: true))));
    }

    [Fact]
    public Task Program_writes_the_tables_into_the_repository()
    {
        return WithRepository(async root =>
        {
            Assert.Equal(0, await Program.Main([root]));
            Assert.Equal(["RolexA1Dfa.cs", "RolexR1C1Dfa.cs"], Directory.GetFiles(Path.Combine(root, "src/ClosedXML.Parser/Rolex")).Select(Path.GetFileName).Order());
        });
    }

    [Theory]
    [InlineData("'a''b'!A1")]
    [InlineData("'a'''!A1")]
    [InlineData("'a:b'''!A1")]
    [InlineData("'a'':b'!A1")]
    [InlineData("'''a'!A1")]
    [InlineData("'a:'''!A1")]
    [InlineData("T[ ]")]
    [InlineData("T[a[b]]")]
    public void Tokens_are_equal_to_the_tokens_of_the_antlr_lexer(string formula)
    {
        Assert.Equal(AssertFormula.GetAntlrTokens(formula), RolexLexer.GetTokensA1(formula));
    }

    private static async Task WithRepository(Func<string, Task> action)
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            var grammarDirectory = root.CreateSubdirectory("src/ClosedXML.ANTLR");
            root.CreateSubdirectory("src/ClosedXML.Parser/Rolex");
            var grammar = await File.ReadAllTextAsync(Path.Combine(DataDirectory, "FormulaLexer.g4"));
            await File.WriteAllTextAsync(Path.Combine(grammarDirectory.FullName, "FormulaLexer.g4"), grammar);
            await action(root.FullName);
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    private static LexerAutomaton CreateAutomaton(string grammar) => LexerAutomaton.Create(LexerGrammar.ReadA1(grammar));

    private static (int Token, int Length) GetToken(string grammar, string text)
    {
        var states = CreateAutomaton(grammar).States;
        var result = (LexerAutomaton.NoToken, 0);
        var state = 0;
        var length = 0;
        foreach (var rune in text.EnumerateRunes())
        {
            var transition = states[state].Transitions.Where(x => x.First <= rune.Value && rune.Value <= x.Last).ToList();
            if (transition.Count == 0)
                break;

            state = Assert.Single(transition).Target;
            ++length;
            if (states[state].Token != LexerAutomaton.NoToken)
                result = (states[state].Token, length);
        }

        return result;
    }
}
