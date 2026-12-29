using ClosedXML.Parser.Rolex;
using Xunit;

namespace ClosedXML.Parser.Tests;

public class RolexLexerTokenStartTests
{
    [Theory]
    [Trait("Issue", "83")]
    [InlineData("x_1:y", 0, true)]
    [InlineData("x_1:y", 3, true)]
    [InlineData("x_1:y", 5, true)]
    [InlineData("x:y", 1, false)] // The columns X to Y are one token.
    [InlineData("1+x:Sheet1!A1", 3, false)] // The range of sheets is one token.
    [InlineData("\"a:b", 2, false)] // The text has no end, so it is not a token.
    public void Index_is_the_start_of_a_token(string formula, int index, bool expected)
    {
        Assert.Equal(expected, RolexLexer.IsTokenStartA1(formula, index));
    }
}
