namespace ClosedXML.Parser.Tests.Rules;

public class NameReferenceRuleTests
{
    [Fact]
    public void Name_is_recognized()
    {
        var expectedNode = new NameNode("SomeName");
        AssertFormula.SingleNodeParsed("SomeName", expectedNode);
    }

    [Fact]
    public void Sheet_name_is_recognized()
    {
        var expectedNode = new SheetNameNode("Sheet", "SomeName");
        AssertFormula.SingleNodeParsed("Sheet!SomeName", expectedNode);
    }

    [Fact]
    public void External_name_is_recognized()
    {
        var expectedNode = new ExternalNameNode(2, "SomeName");
        AssertFormula.SingleNodeParsed("[2]!SomeName", expectedNode);
    }

    // A DDE link has names of items with any character. Two apostrophes are one apostrophe of the name.
    [Theory]
    [Trait("Issue", "73")]
    [InlineData("[1]!'EURUSD,BID'", "EURUSD,BID")]
    [InlineData("[1]!'NG:F [1]*?\\/!#{}\"\n'", "NG:F [1]*?\\/!#{}\"\n")]
    [InlineData("[1]!'''CB03 Govt,<CUSIP>[YLD_YTM_MID]'''", "'CB03 Govt,<CUSIP>[YLD_YTM_MID]'")]
    [InlineData("[1]!'a''''b'", "a''b")]
    [InlineData("[1]!''''", "'")]
    [InlineData("[1]!'\U0001F600'", "\U0001F600")]
    [InlineData("[1]!'SomeName'", "SomeName")]
    public void External_name_can_have_quotes(string formula, string expectedName)
    {
        AssertFormula.SingleNodeParsed(formula, new ExternalNameNode(1, expectedName));
        AssertFormula.CstParsed(formula);
    }

    [Theory]
    [InlineData("SomeName", "[1]!SomeName")]
    [InlineData("EURUSD,BID", "[1]!'EURUSD,BID'")]
    [InlineData("It's", "[1]!'It''s'")]
    [InlineData("'abc", "[1]!'''abc'")]
    [InlineData("a/b", "[1]!'a/b'")]
    [InlineData("NG:F", "[1]!'NG:F'")]
    [InlineData("a[b]", "[1]!'a[b]'")]
    [InlineData("?a", "[1]!'?a'")]
    [InlineData("\\a.b?1", "[1]!\\a.b?1")]
    public void Display_string_of_external_name_has_the_necessary_quotes(string name, string expected)
    {
        Assert.Equal(expected, new ExternalNameNode(1, name).GetDisplayString(ReferenceStyle.A1));
    }

    [Theory]
    [Trait("Issue", "73")]
    [InlineData("[1]!'EURUSD,BID'+1")]
    [InlineData("SUM([1]!'EURUSD,BID','[1]Sheet, 1'!$A$1)")]
    [InlineData("([1]!'A1',[1]!'b c')")]
    [InlineData("IF([1]!'a''b'=\"'\",'It''s'!$A$1,\"x'y\")")]
    public void External_name_with_quotes_can_be_an_operand(string formula)
    {
        AssertFormula.CstParsed(formula);
        Assert.Equal(formula, FormulaConverter.ToA1(FormulaConverter.ToR1C1(formula, 1, 1), 1, 1));
    }

    [Theory]
    [Trait("Issue", "73")]
    [InlineData("'EURUSD,BID'")]
    [InlineData("[1]!''")]
    [InlineData("[1]!'EURUSD")]
    [InlineData("[1]!'EUR'USD'")]
    [InlineData("[1]!'T'[a]")]
    [InlineData("[1]!'f'(1)")]
    [InlineData("Sheet1!'EURUSD,BID'")]
    public void Name_with_quotes_is_only_after_the_prefix_of_a_workbook(string formula)
    {
        Assert.Throws<ParsingException>(() => FormulaParser<ScalarValue, AstNode, Ctx>.CellFormulaA1(formula, new Ctx(), new F()));
    }

    [Fact]
    public void External_sheet_name_is_recognized()
    {
        var expectedNode = new ExternalSheetNameNode(14, "Sheet", "SomeName");
        AssertFormula.SingleNodeParsed("[14]Sheet!SomeName", expectedNode);
    }
}