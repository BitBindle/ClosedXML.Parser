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
            var antlrTokens = AssertFormula.GetAntlrTokens(formula);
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
}


