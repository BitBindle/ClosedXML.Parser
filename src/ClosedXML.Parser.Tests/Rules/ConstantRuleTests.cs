namespace ClosedXML.Parser.Tests.Rules;

public class ConstantRuleTests
{
    [Theory]
    [InlineData("#DIV/0!")]
    [InlineData("#N/A")]
    [InlineData("#NAME?")]
    [InlineData("#NULL!")]
    [InlineData("#NUM!")]
    [InlineData("#VALUE!")]
    [InlineData("#GETTING_DATA")]
    public void NonRefErrors(string error)
    {
        AssertFormula.SingleNodeParsed(error, new ValueNode("Error", error));
        AssertFormula.SingleNodeParsed(error.ToLowerInvariant(), new ValueNode("Error", error));
    }

    [Theory]
    [Trait("Issue", "58")]
    [InlineData("#DIV/0!")]
    [InlineData("#N/A")]
    [InlineData("#NAME?")]
    [InlineData("#NULL!")]
    [InlineData("#NUM!")]
    [InlineData("#VALUE!")]
    [InlineData("#GETTING_DATA")]
    [InlineData("#REF!")]
    public void Error_can_be_after_space_at_start_of_formula(string error)
    {
        AssertFormula.SingleNodeParsed(" " + error, new ValueNode("Error", error));
        AssertFormula.SingleNodeParsed(" \n " + error.ToLowerInvariant() + " ", new ValueNode("Error", error));
    }

    [Theory]
    [Trait("Issue", "58")]
    [InlineData("( #N/A)")]
    [InlineData("1+ #N/A")]
    [InlineData("- #N/A")]
    [InlineData("@ #N/A")]
    [InlineData("F( #N/A)")]
    [InlineData("F(1, #N/A)")]
    [InlineData("{ #N/A}")]
    [InlineData("{1; #N/A}")]
    public void Space_before_error_has_no_meaning_after_operator_brace_and_separator(string formula)
    {
        var formulaWithoutSpace = formula.Replace(" ", string.Empty);
        var expectedNode = FormulaParser<ScalarValue, AstNode, Ctx>.CellFormulaA1(formulaWithoutSpace, new Ctx(), new F());

        AssertFormula.SingleNodeParsed(formula, expectedNode);
        AssertFormula.SingleNodeParsed(formula.Replace(' ', '\n'), expectedNode);
    }

    [Fact]
    [Trait("Issue", "58")]
    public void Error_after_space_is_operand_of_intersection_only_if_it_is_reference()
    {
        // The grammar has only references as operands of the intersection operator.
        AssertFormula.CheckParsingErrorContains("A1 #N/A", "Unexpected token NONREF_ERRORS");
    }

    [Theory]
    [InlineData("TRUE", true)]
    [InlineData("FALSE", false)]
    public void LogicalConstant(string formula, bool value)
    {
        AssertFormula.SingleNodeParsed(formula, new ValueNode("Logical", value));
        AssertFormula.SingleNodeParsed(formula.ToLowerInvariant(), new ValueNode("Logical", value));
    }

    [Theory]
    [InlineData("1.5e2", 150.0)]
    [InlineData("25.0e-2", 0.25)]
    [InlineData("1", 1.0)]
    [InlineData("5.4", 5.4)]
    public void NumericalConstant(string formula, double value)
    {
        AssertFormula.SingleNodeParsed(formula, new ValueNode("Number", value));
        AssertFormula.SingleNodeParsed(formula.ToUpperInvariant(), new ValueNode("Number", value));
    }

    [Theory]
    [InlineData("\"Hello\"", "Hello")]
    [InlineData("\"Tom \"\"Ben\"\"\"", "Tom \"Ben\"")]
    [InlineData("\"\"", "")]
    public void StringConstant(string formula, string text)
    {
        AssertFormula.SingleNodeParsed(formula, new ValueNode("Text", text));
    }

    [Fact]
    public void Single_element_array()
    {
        AssertFormula.SingleNodeParsed("{1}", new ArrayNode(1, 1, new[] { new ScalarValue(1) }));
    }

    [Fact]
    public void Array_can_contain_number_logical_text_or_error()
    {
        AssertFormula.SingleNodeParsed("{ 1.5 , true , \"Test\" , #n/a }", new ArrayNode(1, 4, new[]
        {
            new ScalarValue(1.5),
            new ScalarValue(true),
            new ScalarValue("Test"),
            new ScalarValue("Error", "#N/A"),
        }));
    }

    [Theory]
    [InlineData("{\"a\";\"b!c\"}", "a", "b!c")]
    [InlineData("{\"Data!E1:E2\";\"Data!A1:A2\"}", "Data!E1:E2", "Data!A1:A2")]
    [InlineData("{\"!\" ; \"'a'!\"}", "!", "'a'!")]
    [Trait("Issue", "70")]
    public void Text_after_a_semicolon_can_contain_an_exclamation_mark(string formula, string first, string second)
    {
        // Without a comma or a space, a sheet name could be the longest token at the semicolon.
        AssertFormula.SingleNodeParsed(formula, new ArrayNode(2, 1, new[] { new ScalarValue(first), new ScalarValue(second) }));
    }

    [Theory]
    [InlineData("{\"a\";\"b!c\"}")]
    [InlineData("{1;\"b!c\"}")]
    [InlineData("{TRUE;\"b!c\"}")]
    [Trait("Issue", "70")]
    public void Array_with_an_exclamation_mark_in_a_text_is_equal_in_both_styles(string formula)
    {
        Assert.Equal(formula, FormulaConverter.ToR1C1(formula, 1, 1));
        Assert.Equal(formula, FormulaConverter.ToA1(formula, 1, 1));
    }

    [Theory]
    [InlineData("a;b!A1")]
    [InlineData("a\"b!A1")]
    [Trait("Issue", "70")]
    public void Sheet_name_with_a_semicolon_or_a_quotation_mark_needs_apostrophes(string reference)
    {
        Assert.Throws<ParsingException>(() => FormulaConverter.ToR1C1(reference, 1, 1));

        var quoted = "'" + reference.Replace("!", "'!");
        Assert.Equal(quoted, FormulaConverter.ToA1(FormulaConverter.ToR1C1(quoted, 1, 1), 1, 1));
    }

    [Fact]
    public void Number_in_array_can_have_plus_prefix()
    {
        AssertFormula.SingleNodeParsed("{+3}", new ArrayNode(1, 1, new[] { new ScalarValue(3) }));
    }

    [Theory]
    [InlineData("#REF!")]
    [InlineData("#DIV/0!")]
    [InlineData("#N/A")]
    [InlineData("#NAME?")]
    [InlineData("#NULL!")]
    [InlineData("#NUM!")]
    [InlineData("#VALUE!")]
    [InlineData("#GETTING_DATA")]
    public void Array_can_contain_errors(string error)
    {
        AssertFormula.SingleNodeParsed($"{{{error}}}", new ArrayNode(1, 1, new[] { new ScalarValue("Error", error) }));
    }

    [Fact]
    public void Array_cant_contain_blanks()
    {
        AssertFormula.CheckParsingErrorContains("{1,,}", " Unexpected token COMMA.");
    }

    [Fact]
    public void Empty_array_is_unparsable()
    {
        AssertFormula.CheckParsingErrorContains("{}", "Unexpected token CLOSE_CURLY.");
    }

    [Fact]
    public void Rows_of_array_must_have_same_size()
    {
        AssertFormula.CheckParsingErrorContains("{1,2;3,4;5;6,7}", "Rows of an array don't have same size.");
    }
}