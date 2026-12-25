namespace ClosedXML.Parser.Tests.Rules;

public class RefImplicitExpressionRuleTests
{
    [Fact]
    public void Implicit_intersection_operator_has_lower_priority_than_range()
    {
        var expectedNode =
            new UnaryNode(
                UnaryOperation.ImplicitIntersection,
                new BinaryNode(
                    BinaryOperation.Range,
                    new ReferenceNode(new ReferenceArea(new RowCol(1, 1, A1), new RowCol(2, 1, A1))),
                    new ReferenceNode(new ReferenceArea(3, 1, A1))));
        AssertFormula.SingleNodeParsed("@A1:A2:A3", expectedNode);
    }

    [Theory]
    [Trait("Issue", "2")]
    [InlineData("(A1)@")]
    [InlineData("((A1))@")]
    [InlineData("SUM((A1)@)")]
    [InlineData("(A1)@B2")]
    [InlineData("(A1:B2)@,C3")]
    public void Implicit_intersection_operator_after_reference_in_braces_is_error(string formula)
    {
        // The implicit intersection operator is a prefix operator. Excel does not accept it after an operand.
        Assert.Throws<ParsingException>(() => FormulaParser<ScalarValue, AstNode, Ctx>.CellFormulaA1(formula, new Ctx(), new F()));
    }

    [Theory]
    [Trait("Issue", "53")]
    [InlineData("A1:@B2")]
    [InlineData("A1:@Sheet1!B2")]
    [InlineData("name:@Sheet1!B2")]
    [InlineData("A1 @B2")]
    [InlineData("A1 @Sheet1!B2")]
    public void Implicit_intersection_operator_before_second_operand_of_range_or_intersection_is_error(string formula)
    {
        // The grammar permits the operator only before a complete range or intersection.
        AssertFormula.CheckParsingErrorContains(formula, "");
    }

    [Fact]
    [Trait("Issue", "2")]
    public void Implicit_intersection_operator_before_reference_in_braces_is_parsed()
    {
        var intersectA1 =
            new UnaryNode(
                UnaryOperation.ImplicitIntersection,
                new ReferenceNode(new ReferenceArea(1, 1, A1)));
        AssertFormula.SingleNodeParsed("@(A1)", intersectA1);
        AssertFormula.SingleNodeParsed("(@A1)", intersectA1);

        var unionWithIntersectB2 =
            new BinaryNode(
                BinaryOperation.Union,
                new ReferenceNode(new ReferenceArea(1, 1, A1)),
                new UnaryNode(
                    UnaryOperation.ImplicitIntersection,
                    new ReferenceNode(new ReferenceArea(2, 2, A1))));
        AssertFormula.SingleNodeParsed("(A1),@B2", unionWithIntersectB2);
    }

    [Fact]
    public void Implicit_intersection_operator_is_parsed_in_argument()
    {
        var a1 = new ReferenceNode(new ReferenceArea(1, 1, A1));
        var intersectA1 = new UnaryNode(UnaryOperation.ImplicitIntersection, a1);
        AssertFormula.SingleNodeParsed("SUM(@A1,-@A1)", new FunctionNode("SUM")
        {
            Children = new AstNode[] { intersectA1, new UnaryNode(UnaryOperation.Minus, intersectA1) }
        });
        AssertFormula.SingleNodeParsed("SUM(1+@A1 A1)", new FunctionNode("SUM")
        {
            Children = new AstNode[]
            {
                new BinaryNode(BinaryOperation.Addition,
                    new ValueNode(1),
                    new UnaryNode(UnaryOperation.ImplicitIntersection, new BinaryNode(BinaryOperation.Intersection, a1, a1)))
            }
        });
    }

    [Fact]
    [Trait("Issue", "53")]
    public void Implicit_intersection_operator_before_sheet_name_is_not_part_of_sheet_name()
    {
        var a1 = new ReferenceArea(1, 1, A1);
        var rows = new ReferenceArea(new RowCol(ReferenceAxisType.Relative, 1, ReferenceAxisType.None, 0, A1), new RowCol(ReferenceAxisType.Relative, 4, ReferenceAxisType.None, 0, A1));
        var a1A4 = new ReferenceArea(new RowCol(1, 1, A1), new RowCol(4, 1, A1));

        AssertIntersection("@Sheet1!A1:A4", new SheetReferenceNode("Sheet1", a1A4));
        AssertIntersection("@Sheet1!1:4", new SheetReferenceNode("Sheet1", rows));
        AssertIntersection("@Sheet1!name", new SheetNameNode("Sheet1", "name"));
        AssertIntersection("@Sheet1:Sheet2!A1", new Reference3DNode("Sheet1", "Sheet2", a1));
        AssertIntersection("@AB:Sheet2!A1", new Reference3DNode("AB", "Sheet2", a1));
        AssertIntersection("@[3]Sheet1!A1", new ExternalSheetReferenceNode(3, "Sheet1", a1));
        AssertIntersection("@ \n Sheet1!A1", new SheetReferenceNode("Sheet1", a1));
        AssertIntersection("@'Sheet1'!A1", new SheetReferenceNode("Sheet1", a1));
        AssertIntersection("@@Sheet1!A1", new UnaryNode(UnaryOperation.ImplicitIntersection, new SheetReferenceNode("Sheet1", a1)));

        // The line breaks before the operator are a part of its token.
        AssertIntersection("\n@Sheet1!A1", new SheetReferenceNode("Sheet1", a1));
        AssertIntersection("\r\n@Sheet1!A1", new SheetReferenceNode("Sheet1", a1));

        // Only an unquoted name can not start with the operator.
        AssertFormula.SingleNodeParsed("'@Sheet1'!A1", new SheetReferenceNode("@Sheet1", a1));
        AssertFormula.SingleNodeParsed("a@b!A1", new SheetReferenceNode("a@b", a1));

        static void AssertIntersection(string formula, AstNode reference)
        {
            AssertFormula.SingleNodeParsed(formula, new UnaryNode(UnaryOperation.ImplicitIntersection, reference));
        }
    }
}
