namespace ClosedXML.Parser.Tests.Rules;

public class RefFunctionCallRuleTests
{
    [Fact]
    public void Ref_functions_are_recognized()
    {
        var expected = new FunctionNode("IF") { Children = new AstNode[] { new ValueNode("Logical", true) } };
        AssertFormula.SingleNodeParsed("IF(TRUE)", expected);
    }

    [Fact]
    public void Ref_functions_can_have_whitespaces_around_braces()
    {
        var expected = new FunctionNode("CHOOSE") { Children = new AstNode[] { new ValueNode("Logical", true), new ValueNode("Number", 5.0) } };
        AssertFormula.SingleNodeParsed("CHOOSE(  TRUE, 5  )", expected);
    }

    [Theory]
    [Trait("Issue", "50")]
    [Trait("Issue", "67")]
    [InlineData("XLOOKUP")]
    [InlineData("_xlfn.XLOOKUP")]
    [InlineData("_XLFN.xlookup")]
    [InlineData("_xlfn.ANCHORARRAY")]
    [InlineData("ANCHORARRAY")]
    [InlineData("_xlfn.SINGLE")]
    [InlineData("SINGLE")]
    [InlineData("_xlfn.IFS")]
    [InlineData("IFS")]
    [InlineData("_xlfn.SWITCH")]
    [InlineData("switch")]
    [InlineData("_xlfn.TAKE")]
    [InlineData("TAKE")]
    [InlineData("_xlfn.DROP")]
    [InlineData("DROP")]
    [InlineData("_xlfn.LET")]
    [InlineData("LET")]
    [InlineData("_xlfn.LAMBDA")]
    [InlineData("LAMBDA")]
    [InlineData("_xlfn.TRIMRANGE")]
    [InlineData("TRIMRANGE")]
    [InlineData("_xlfn._TRO_ALL")]
    [InlineData("_xlfn._TRO_LEADING")]
    [InlineData("_xlfn._TRO_TRAILING")]
    [InlineData("_TRO_TRAILING")]
    public void Future_ref_function_is_operand_of_reference_operator(string name)
    {
        var a1 = new ReferenceNode(new ReferenceArea(new RowCol(1, 1, A1)));
        var function = new FunctionNode(name) { Children = new AstNode[] { a1 } };

        AssertFormula.SingleNodeParsed($"{name}(A1):{name}(A1)", new BinaryNode(BinaryOperation.Range, function, function));
        AssertFormula.SingleNodeParsed($"A1:{name}( A1 )", new BinaryNode(BinaryOperation.Range, a1, function));
        AssertFormula.SingleNodeParsed($"{name}(A1) {name}(A1)", new BinaryNode(BinaryOperation.Intersection, function, function));
        AssertFormula.SingleNodeParsed($"A1 {name}(A1)", new BinaryNode(BinaryOperation.Intersection, a1, function));
        AssertFormula.SingleNodeParsed($"({name}(A1),A1)", new BinaryNode(BinaryOperation.Union, function, a1));
        AssertFormula.SingleNodeParsed($"{name}(A1)#", new UnaryNode(UnaryOperation.SpillRange, function));
        AssertFormula.SingleNodeParsed($"({name}(A1)):A1", new BinaryNode(BinaryOperation.Range, function, a1));
        AssertFormula.SingleNodeParsed($"SUM(({name}(A1)) A1)", new FunctionNode("SUM")
        {
            Children = new AstNode[] { new BinaryNode(BinaryOperation.Intersection, function, a1) }
        });
        AssertFormula.SingleNodeParsed($"@{name}(A1)", new UnaryNode(UnaryOperation.ImplicitIntersection, function));
        AssertFormula.SingleNodeParsed($"SUM({name}(A1):A1)", new FunctionNode("SUM")
        {
            Children = new AstNode[] { new BinaryNode(BinaryOperation.Range, function, a1) }
        });
    }

    [Fact]
    public void Future_ref_function_is_operand_of_value_operator()
    {
        var a1 = new ReferenceNode(new ReferenceArea(new RowCol(1, 1, A1)));
        var function = new FunctionNode("XLOOKUP") { Children = new AstNode[] { a1 } };
        AssertFormula.SingleNodeParsed("XLOOKUP(A1)+1", new BinaryNode(BinaryOperation.Addition, function, new ValueNode(1)));
        AssertFormula.SingleNodeParsed("-XLOOKUP(A1)%", new UnaryNode(UnaryOperation.Percent, new UnaryNode(UnaryOperation.Minus, function)));
    }

    [Theory]
    [InlineData("XLOOKUPS(A1):A1")]
    [InlineData("_xlfn.XMATCH(A1):A1")]
    [InlineData("SHEET1(A1):A1")]
    [InlineData("CHOOSEROWS(A1,1):A1")]
    [InlineData("IFERROR(A1,1):A1")]
    [InlineData("LEN(A1):A1")]
    [InlineData("TRUNC(A1):A1")]
    [InlineData("OBJECT(A1):A1")]
    public void Other_function_is_not_operand_of_reference_operator(string formula)
    {
        AssertFormula.CheckParsingErrorContains(formula, "wasn't parsed correctly");
    }

    [Fact]
    public void Function_of_sheet_can_have_name_of_future_ref_function()
    {
        AssertFormula.SingleNodeParsed("Sheet!XLOOKUP(TRUE)", new FunctionNode("Sheet", "XLOOKUP") { Children = new AstNode[] { new ValueNode("Logical", true) } });
    }
}