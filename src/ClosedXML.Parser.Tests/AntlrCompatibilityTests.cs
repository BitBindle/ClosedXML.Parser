using ClosedXML.Parser.Rolex;

namespace ClosedXML.Parser.Tests;

/// <summary>
/// ANTLR parser is the source of truth. This test class checks that ANTLR output and Rolex/RDP have same output.
/// </summary>
public class AntlrCompatibilityTests
{
    [Theory]
    [InlineData("./data/enron/formulas.csv")]
    [InlineData("./data/euses/formulas.csv")]
    [InlineData("./data/contributions/formulas.csv")]
    public void Produce_same_tokens_for_data_sets(string dataSetFile)
    {
        foreach (var formula in DataSets.ReadCsv(dataSetFile))
        {
            var antlrTokens = SeparateSpaceBeforeWorkbook(formula, AssertFormula.GetAntlrTokens(formula));
            var rolexTokens = RolexLexer.GetTokensA1(formula.AsSpan());

            Assert.Equal(antlrTokens, rolexTokens);
        }
    }

    [Fact]
    [Trait("Issue", "53")]
    public void Produce_same_tokens_for_short_texts_with_sheet_names()
    {
        const string characters = "@\nA;:!";
        const int maxLength = 6;

        var texts = new List<string> { "" };
        for (var i = 0; i < texts.Count; ++i)
        {
            var text = texts[i];
            if (text.Length < maxLength)
                texts.AddRange(characters.Select(c => text + c));

            Assert.Equal(AssertFormula.GetAntlrTokens(text), RolexLexer.GetTokensA1(text));
        }
    }

    [Fact]
    [Trait("Issue", "54")]
    public void Produce_same_tokens_for_short_texts_with_workbook_index()
    {
        const string characters = " \n1!A:;";
        const int maxLength = 8;

        var texts = new List<string> { "[1]", " [1]", "\n[1]", "\n [1]", "A [1]" };
        for (var i = 0; i < texts.Count; ++i)
        {
            var text = texts[i];
            if (text.Length < maxLength)
                texts.AddRange(characters.Select(c => text + c));

            Assert.Equal(SeparateSpaceBeforeWorkbook(text, AssertFormula.GetAntlrTokens(text)), RolexLexer.GetTokensA1(text));
        }
    }

    /// <summary>
    /// The grammar of the lexer has the whitespaces before the bracket in the INTRA_TABLE_REFERENCE token. The
    /// Rolex lexer reads them as a separate token, if the bracket is the start of a prefix of a different workbook.
    /// </summary>
    private static IReadOnlyList<Token> SeparateSpaceBeforeWorkbook(string formula, IReadOnlyList<Token> tokens)
    {
        for (var i = 0; i < tokens.Count; ++i)
        {
            var token = tokens[i];
            if (token.SymbolId != Token.INTRA_TABLE_REFERENCE)
                continue;

            var text = formula.Substring(token.StartIndex, token.Length);
            var whitespaces = text[..text.IndexOf('[')];
            if (!whitespaces.Contains(' ') || !text.EndsWith(']'))
                continue;

            var bracketIndex = token.StartIndex + whitespaces.Length;
            var tokensAtBracket = AssertFormula.GetAntlrTokens(formula[bracketIndex..]);
            if (tokensAtBracket[0].SymbolId is not (Token.BOOK_PREFIX or Token.SINGLE_SHEET_PREFIX or Token.SHEET_RANGE_PREFIX))
                continue;

            var separateTokens = tokens.Take(i).ToList();
            separateTokens.Add(new Token(Token.SPACE, token.StartIndex, whitespaces.Length));
            separateTokens.AddRange(tokensAtBracket.Select(x => new Token(x.SymbolId, x.StartIndex + bracketIndex, x.Length)));
            tokens = separateTokens;
        }

        return tokens;
    }
}


