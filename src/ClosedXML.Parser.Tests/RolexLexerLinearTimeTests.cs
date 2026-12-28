using System.Diagnostics;
using ClosedXML.Parser.Rolex;

namespace ClosedXML.Parser.Tests;

/// <summary>
/// Some tokens, for example <c>1</c> and <c>@</c>, are also characters of a sheet name. After such a
/// token, the lexer looks for the <c>!</c> after a sheet name. The lexer must not read the same text
/// again for each token, because a formula from a file can then make the parser slow.
/// </summary>
public class RolexLexerLinearTimeTests
{
    private const int Repeats = 100_000;

    // A linear lexer uses some milliseconds for the long texts. A quadratic lexer uses much more
    // than this limit. The large difference keeps the test stable on a slow computer.
    private static readonly TimeSpan TimeLimit = TimeSpan.FromSeconds(10);

    [Theory]
    [Trait("Issue", "45")]
    [InlineData("@", Token.INTERSECT)]
    [InlineData(";", Token.SEMICOLON)]
    [InlineData("1;", Token.NUMERICAL_CONSTANT, Token.SEMICOLON)]
    [InlineData("1@", Token.NUMERICAL_CONSTANT, Token.INTERSECT)]
    public void Lexer_time_is_linear_for_tokens_that_are_sheet_name_characters(string part, params int[] partSymbols)
    {
        var formula = string.Concat(Enumerable.Repeat(part, Repeats)) + "TRUE";
        var expectedSymbols = Enumerable.Repeat(partSymbols, Repeats)
            .SelectMany(x => x)
            .Append(Token.LOGICAL_CONSTANT)
            .Append(Token.EofSymbolId);

        var stopwatch = Stopwatch.StartNew();
        var tokensA1 = RolexLexer.GetTokensA1(formula);
        var tokensR1C1 = RolexLexer.GetTokensR1C1(formula);
        stopwatch.Stop();

        Assert.Equal(expectedSymbols, tokensA1.Select(x => x.SymbolId));
        Assert.Equal(tokensA1, tokensR1C1);
        Assert.InRange(stopwatch.Elapsed, TimeSpan.Zero, TimeLimit);
    }

    [Theory]
    [InlineData("A:A@", Token.A1_SPAN_REFERENCE, Token.INTERSECT)]
    [InlineData("A:A1@", Token.NAME, Token.COLON, Token.A1_CELL, Token.INTERSECT)]
    public void Lexer_time_is_linear_for_ranges_of_columns(string part, params int[] partSymbols)
    {
        var formula = string.Concat(Enumerable.Repeat(part, Repeats));
        var expectedSymbols = Enumerable.Repeat(partSymbols, Repeats).SelectMany(x => x).Append(Token.EofSymbolId);

        var stopwatch = Stopwatch.StartNew();
        var tokens = RolexLexer.GetTokensA1(formula);
        stopwatch.Stop();

        Assert.Equal(expectedSymbols, tokens.Select(x => x.SymbolId));
        Assert.InRange(stopwatch.Elapsed, TimeSpan.Zero, TimeLimit);
    }

    [Theory]
    [Trait("Issue", "45")]
    [InlineData("1@1@A1")] // The scan for a sheet name fails at the end of the text.
    [InlineData("1@1@A1+1@B2")] // The second operand has a new scan for a sheet name.
    [InlineData("1@1+1@Sheet!A1")] // The first scan fails, but the second scan finds a sheet name.
    [InlineData("1@1:1@Sheet!A1")] // The colon stops the first scan, and the sheet name starts after it.
    [InlineData("A:1@1@A1")] // The scan for a sheet range fails, then the scan for a sheet name fails.
    [InlineData("A:1@1@!A1")] // The sheet range has the characters of a number.
    [InlineData("[1]1@1@A1")] // The scan for a sheet name starts after a workbook index.
    [InlineData(";;;;A1")] // A semicolon is not a part of a sheet name.
    [InlineData(";;:;;Sheet!A1")]
    [InlineData("@@@@A1")] // A sheet name does not start with the intersection operator.
    [InlineData("@@@@A1+@@B2")]
    [InlineData("@@+@@Sheet!A1")]
    [InlineData("@@:@@Sheet!A1")]
    [InlineData("A:@@@A1")]
    [InlineData("A:@@@!A1")]
    [InlineData("A:a@@!A1")] // A sheet name contains the intersection operator.
    [InlineData("A:\n@\nB!A1")] // The operator token starts with a line break.
    [InlineData("\n\r@B!A1")]
    [InlineData("\n\r!A1")]
    [InlineData("[1]@@@A1")]
    [InlineData("{1;2;3;TRUE;\"a;b\";#N/A}")] // Array rows
    [InlineData("@@@'a")] // The tokens before an error
    public void Tokens_after_failed_sheet_name_scan_are_same_as_antlr_tokens(string formula)
    {
        Assert.Equal(AssertFormula.GetAntlrTokens(formula), RolexLexer.GetTokensA1(formula));
    }

    [Fact]
    [Trait("Issue", "45")]
    public void Failed_sheet_name_scan_can_contain_code_point_of_two_chars()
    {
        // The ANTLR lexer counts code points and the Rolex lexer counts chars, so the test has the expected tokens.
        var tokens = RolexLexer.GetTokensA1("1@\uD83D\uDE00@2");

        Assert.Equal(
            new[]
            {
                new Token(Token.NUMERICAL_CONSTANT, 0, 1),
                new Token(Token.INTERSECT, 1, 1),
                new Token(Token.NAME, 2, 2),
                new Token(Token.INTERSECT, 4, 1),
                new Token(Token.NUMERICAL_CONSTANT, 5, 1),
                Token.EofSymbol(6),
            },
            tokens);
    }
}
