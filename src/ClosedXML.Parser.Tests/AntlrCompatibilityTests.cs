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
            var antlrTokens = ApplyLexerRules(formula, AssertFormula.GetAntlrTokens(formula));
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

            Assert.Equal(ApplyLexerRules(text, AssertFormula.GetAntlrTokens(text)), RolexLexer.GetTokensA1(text));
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

            Assert.Equal(ApplyLexerRules(text, AssertFormula.GetAntlrTokens(text)), RolexLexer.GetTokensA1(text));
        }
    }

    [Fact]
    [Trait("Issue", "58")]
    public void Produce_same_tokens_for_short_texts_with_error_values()
    {
        string[] parts = [" ", "\n", "#", "#REF!", "#N/A", "#DIV/0!", "A1", "(", "1"];
        const int maxPartCount = 4;

        var texts = new List<(string Text, int PartCount)> { ("", 0) };
        for (var i = 0; i < texts.Count; ++i)
        {
            var (text, partCount) = texts[i];
            if (partCount < maxPartCount)
                texts.AddRange(parts.Select(x => (text + x, partCount + 1)));

            Assert.Equal(ApplyLexerRules(text, AssertFormula.GetAntlrTokens(text)), RolexLexer.GetTokensA1(text));
        }
    }

    [Fact]
    public void Produce_same_tokens_for_short_texts_with_columns()
    {
        string[] parts = ["A", "$", ":", "1", "(", ".", "_", "\\", "?", "é", " ", "!", "IF", "[A]"];
        const int maxPartCount = 3;

        var texts = new List<(string Text, int PartCount)> { ("A:A", 0), ("$A:A", 0), ("XFD:XFD", 0), ("tax:$A", 0), ("1:1", 0) };
        for (var i = 0; i < texts.Count; ++i)
        {
            var (text, partCount) = texts[i];
            if (partCount < maxPartCount)
                texts.AddRange(parts.Select(x => (text + x, partCount + 1)));

            Assert.Equal(ApplyLexerRules(text, AssertFormula.GetAntlrTokens(text)), RolexLexer.GetTokensA1(text));
        }
    }

    /// <summary>
    /// The grammar of the lexer has the whitespaces before the bracket in the INTRA_TABLE_REFERENCE token and the
    /// whitespaces before the <c>#</c> in the SPILL token. The Rolex lexer reads them as a separate token, if a prefix
    /// of a different workbook or an error value starts after them. It also reads the line breaks at the start of a
    /// formula as a separate token. If a range of columns has a part of a longer operand, e.g. in <c>A:A1</c>, the lexer
    /// reads a name before the colon.
    /// </summary>
    private static IReadOnlyList<Token> ApplyLexerRules(string formula, IReadOnlyList<Token> tokens)
    {
        var lineBreaks = formula[..^formula.TrimStart('\r', '\n', ' ').Length];
        var isStartWithoutToken = tokens[0].SymbolId is Token.SINGLE_SHEET_PREFIX or Token.ErrorSymbolId;
        if (isStartWithoutToken && lineBreaks.Length > 0 && lineBreaks.Length < formula.Length && formula[lineBreaks.Length] != '!')
            tokens = Separate(0, 0, lineBreaks.Length, AssertFormula.GetAntlrTokens(formula[lineBreaks.Length..]));

        for (var i = 0; i < tokens.Count; ++i)
        {
            var token = tokens[i];
            if (token.SymbolId == Token.A1_SPAN_REFERENCE)
            {
                SeparateName(i, token);
                continue;
            }

            if (token.SymbolId is not (Token.INTRA_TABLE_REFERENCE or Token.SPILL))
                continue;

            var text = formula.Substring(token.StartIndex, token.Length);
            var isSpill = token.SymbolId == Token.SPILL;
            var whitespaces = text[..text.IndexOf(isSpill ? '#' : '[')];
            var isBeforeColon = formula[(token.StartIndex + token.Length)..].StartsWith(':');
            var isSpace = whitespaces.Contains(' ') || (i == 0 && whitespaces.Length > 0);
            if (!isSpace || (!isSpill && isBeforeColon))
                continue;

            var operandIndex = token.StartIndex + whitespaces.Length;
            var operandTokens = AssertFormula.GetAntlrTokens(formula[operandIndex..]);
            var isSeparate = isSpill
                ? operandTokens[0].SymbolId is Token.REF_CONSTANT or Token.NONREF_ERRORS
                : operandTokens[0].SymbolId is Token.BOOK_PREFIX or Token.SINGLE_SHEET_PREFIX or Token.SHEET_RANGE_PREFIX;
            if (!isSeparate)
                continue;

            tokens = Separate(i, token.StartIndex, whitespaces.Length, operandTokens);
        }

        return tokens;

        void SeparateName(int tokenCount, Token columns)
        {
            var colonIndex = formula.IndexOf(':', columns.StartIndex);
            var lastTokens = AssertFormula.GetAntlrTokens(formula[(colonIndex + 1)..]);
            var isOperand = lastTokens[0].SymbolId is Token.A1_CELL or Token.NAME or Token.REF_FUNCTION_LIST or Token.USER_DEFINED_FUNCTION_NAME;
            var isLonger = colonIndex + 1 + lastTokens[0].Length > columns.StartIndex + columns.Length;
            var isTable = lastTokens[0].SymbolId == Token.NAME && formula[(columns.StartIndex + columns.Length)..].StartsWith('[');
            if (!char.IsAsciiLetter(formula[columns.StartIndex]) || !isOperand || !(isLonger || isTable))
                return;

            var separateTokens = tokens.Take(tokenCount).ToList();
            separateTokens.Add(new Token(Token.NAME, columns.StartIndex, colonIndex - columns.StartIndex));
            separateTokens.Add(new Token(Token.COLON, colonIndex, 1));
            separateTokens.AddRange(lastTokens.Select(x => new Token(x.SymbolId, x.StartIndex + colonIndex + 1, x.Length)));
            tokens = separateTokens;
        }

        IReadOnlyList<Token> Separate(int tokenCount, int startIndex, int spaceLength, IReadOnlyList<Token> operandTokens)
        {
            var separateTokens = tokens.Take(tokenCount).ToList();
            separateTokens.Add(new Token(Token.SPACE, startIndex, spaceLength));
            separateTokens.AddRange(operandTokens.Select(x => new Token(x.SymbolId, x.StartIndex + startIndex + spaceLength, x.Length)));
            return separateTokens;
        }
    }
}


