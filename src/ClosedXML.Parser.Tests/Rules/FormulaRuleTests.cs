namespace ClosedXML.Parser.Tests.Rules;

public class FormulaRuleTests
{
    [Theory]
    [Trait("Issue", "61")]
    [InlineData("A1")]
    [InlineData("1")]
    [InlineData("\"a\"")]
    [InlineData("#N/A")]
    [InlineData("#REF!A1")]
    [InlineData("name")]
    [InlineData("SUM(A1)")]
    [InlineData("B2(1)")]
    [InlineData("T[a]")]
    [InlineData("!A1")]
    [InlineData("Sheet1!A1")]
    [InlineData("Sheet1!F(1)")]
    [InlineData("'Sheet 1'!A1")]
    [InlineData("A:Sheet1!A1")]
    [InlineData("[1]Sheet1!A1")]
    [InlineData("[1]!name")]
    [InlineData("[1]\nab!A1")]
    [InlineData("(A1)")]
    [InlineData("-A1")]
    [InlineData("@A1")]
    [InlineData("{1,2}")]
    public void Whitespaces_at_start_of_formula_have_no_meaning(string formula)
    {
        var expectedNode = FormulaParser<ScalarValue, AstNode, Ctx>.CellFormulaA1(formula, new Ctx(), new F());

        AssertFormula.SingleNodeParsed(" " + formula, expectedNode);
        AssertFormula.SingleNodeParsed("\n " + formula, expectedNode);

        // A sheet name can have only line breaks, so `\n!A1` refers to a sheet.
        if (formula[0] == '!')
            return;

        AssertFormula.SingleNodeParsed("\n" + formula, expectedNode);
        AssertFormula.SingleNodeParsed("\r\n" + formula, expectedNode);
    }

    [Theory]
    [Trait("Issue", "61")]
    [InlineData("\n!A1", "\n")]
    [InlineData("\r\n!A1", "\r\n")]
    public void Line_breaks_before_exclamation_mark_are_sheet_name(string formula, string sheet)
    {
        AssertFormula.SingleNodeParsed(formula, new SheetReferenceNode(sheet, new ReferenceArea(1, 1, A1)));
    }

    [Theory]
    [Trait("Issue", "61")]
    [InlineData("\n")]
    [InlineData("\r\n^")]
    [InlineData("A1\n1")]
    public void Line_break_without_operand_is_error(string formula)
    {
        Assert.Throws<ParsingException>(() => FormulaParser<ScalarValue, AstNode, Ctx>.CellFormulaA1(formula, new Ctx(), new F()));
    }

    [Fact]
    public void Additional_text_after_expression_is_error()
    {
        AssertFormula.CheckParsingErrorContains("A1)", "The formula `A1)` wasn't parsed correctly. The expression `A1` was parsed, but the rest `)` wasn't.");
    }
}