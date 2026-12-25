using ClosedXML.Parser.Rolex;

namespace ClosedXML.Parser.Tests;

public class RolexLexerTokenListTests
{
    [Fact]
    [Trait("Issue", "21")]
    public void Empty_formula_has_only_end_token()
    {
        var tokens = RolexLexer.GetTokensA1(string.Empty);

        var token = Assert.Single(tokens);
        Assert.Equal(Token.EofSymbolId, token.SymbolId);
        Assert.Equal(0, token.StartIndex);
    }

    [Theory]
    [Trait("Issue", "21")]
    [InlineData(1)]
    [InlineData(200)]
    [InlineData(5000)]
    public void Lexer_gives_all_tokens_when_formula_has_more_tokens_than_initial_capacity(int operandCount)
    {
        // The formula 1+1+...+1 has more tokens than the half of its length. One operand is the shortest case.
        var formula = string.Join("+", Enumerable.Repeat("1", operandCount));

        var tokens = RolexLexer.GetTokensA1(formula);

        Assert.Equal(2 * operandCount, tokens.Count);
        for (var i = 0; i < tokens.Count - 1; ++i)
        {
            Assert.Equal(i, tokens[i].StartIndex);
            Assert.Equal(i % 2 == 0 ? Token.NUMERICAL_CONSTANT : Token.PLUS, tokens[i].SymbolId);
        }

        Assert.Equal(Token.EofSymbolId, tokens[^1].SymbolId);
        Assert.Equal(formula.Length, tokens[^1].StartIndex);
    }

    [Theory]
    [Trait("Issue", "54")]
    [InlineData(" [1]Sheet1!A1", Token.SPACE, Token.SINGLE_SHEET_PREFIX, Token.A1_CELL)]
    [InlineData("\n  [12]Sheet1:Sheet2!A1", Token.SPACE, Token.SHEET_RANGE_PREFIX, Token.A1_CELL)]
    [InlineData(" [1]!name", Token.SPACE, Token.BOOK_PREFIX, Token.NAME)]
    [InlineData(" [1] ", Token.INTRA_TABLE_REFERENCE)]
    [InlineData(" [1a]", Token.INTRA_TABLE_REFERENCE)]
    [InlineData(" [1]Sheet1", Token.INTRA_TABLE_REFERENCE, Token.NAME)]
    [InlineData("\n[1]Sheet1!A1", Token.SPACE, Token.SINGLE_SHEET_PREFIX, Token.A1_CELL)]
    public void Space_before_prefix_of_different_workbook_is_separate_token(string formula, params int[] expectedSymbols)
    {
        Assert.Equal(expectedSymbols.Append(Token.EofSymbolId), RolexLexer.GetTokensA1(formula).Select(x => x.SymbolId));
        var r1c1Tokens = RolexLexer.GetTokensR1C1(formula.Replace("!A1", "!R1C1"));
        Assert.Equal(expectedSymbols.Append(Token.EofSymbolId), r1c1Tokens.Select(x => x.SymbolId));

        Span<Token> buffer = stackalloc Token[6];
        var count = RolexLexer.GetTokensA1(formula, buffer);
        Assert.Equal(RolexLexer.GetTokensA1(formula), buffer[..count].ToArray());
    }

    [Theory]
    [Trait("Issue", "58")]
    [InlineData(" #N/A", Token.SPACE, Token.NONREF_ERRORS)]
    [InlineData(" \n#REF!", Token.SPACE, Token.REF_CONSTANT)]
    [InlineData("name #REF!", Token.NAME, Token.SPACE, Token.REF_CONSTANT)]
    [InlineData("name #", Token.NAME, Token.SPILL)]
    [InlineData("name # #N/A", Token.NAME, Token.SPILL, Token.NONREF_ERRORS)]
    [InlineData("name #N", Token.NAME, Token.SPILL, Token.NAME)]
    [InlineData("name\n#REF!", Token.NAME, Token.SPILL, Token.SINGLE_SHEET_PREFIX)]
    public void Space_before_error_is_separate_token(string formula, params int[] expectedSymbols)
    {
        Assert.Equal(expectedSymbols.Append(Token.EofSymbolId), RolexLexer.GetTokensA1(formula).Select(x => x.SymbolId));
        Assert.Equal(expectedSymbols.Append(Token.EofSymbolId), RolexLexer.GetTokensR1C1(formula).Select(x => x.SymbolId));
    }

    [Theory]
    [Trait("Issue", "61")]
    [InlineData("\nSheet1!name", Token.SPACE, Token.SINGLE_SHEET_PREFIX, Token.NAME)]
    [InlineData("\r\nname", Token.SPACE, Token.NAME)]
    [InlineData("\n#N/A", Token.SPACE, Token.NONREF_ERRORS)]
    [InlineData("\n!name", Token.SINGLE_SHEET_PREFIX, Token.NAME)]
    [InlineData("\n(name", Token.OPEN_BRACE, Token.NAME)]
    [InlineData("\n[a]", Token.INTRA_TABLE_REFERENCE)]
    [InlineData("1+\nSheet1!name", Token.NUMERICAL_CONSTANT, Token.PLUS, Token.SINGLE_SHEET_PREFIX, Token.NAME)]
    public void Line_breaks_at_start_are_separate_token_if_no_other_token_includes_them(string formula, params int[] expectedSymbols)
    {
        Assert.Equal(expectedSymbols.Append(Token.EofSymbolId), RolexLexer.GetTokensA1(formula).Select(x => x.SymbolId));
        Assert.Equal(expectedSymbols.Append(Token.EofSymbolId), RolexLexer.GetTokensR1C1(formula).Select(x => x.SymbolId));
    }

    [Theory]
    [Trait("Issue", "22")]
    [InlineData("", 1, Token.EofSymbolId)]
    [InlineData("1+2", 4, Token.EofSymbolId)]
    [InlineData("1+2+3", 6, Token.EofSymbolId)]
    [InlineData("1+2+3+", 6, Token.PLUS)]
    [InlineData("1+2+3+4", 6, Token.PLUS)]
    [InlineData("1+\"", 3, Token.ErrorSymbolId)]
    public void Lexer_stops_when_token_buffer_is_full(string formula, int expectedCount, int expectedLastSymbolId)
    {
        Span<Token> buffer = stackalloc Token[6];

        var count = RolexLexer.GetTokensA1(formula, buffer);

        // The tokens in the buffer are the same as the first tokens of the full list.
        Assert.Equal(expectedCount, count);
        Assert.Equal(expectedLastSymbolId, buffer[count - 1].SymbolId);
        var allTokens = RolexLexer.GetTokensA1(formula);
        for (var i = 0; i < count; ++i)
        {
            Assert.Equal(allTokens[i].SymbolId, buffer[i].SymbolId);
            Assert.Equal(allTokens[i].StartIndex, buffer[i].StartIndex);
            Assert.Equal(allTokens[i].Length, buffer[i].Length);
        }
    }
}
