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

    [Fact]
    [Trait("Issue", "55")]
    public void Implicit_intersection_operator_before_second_operand_of_range_or_intersection_is_parsed()
    {
        var a1 = new ReferenceNode(new ReferenceArea(1, 1, A1));
        var b2 = new ReferenceNode(new ReferenceArea(2, 2, A1));
        var sheetB2 = new SheetReferenceNode("Sheet1", new ReferenceArea(2, 2, A1));

        AssertFormula.SingleNodeParsed("A1:@B2", Range(a1, Intersect(b2)));
        AssertFormula.SingleNodeParsed("A1 : @ B2", Range(a1, Intersect(b2)));
        AssertFormula.SingleNodeParsed("A1:@@B2", Range(a1, Intersect(Intersect(b2))));
        AssertFormula.SingleNodeParsed("A1:@Sheet1!B2", Range(a1, Intersect(sheetB2)));
        AssertFormula.SingleNodeParsed("name:@Sheet1!B2", Range(new NameNode("name"), Intersect(sheetB2)));
        AssertFormula.SingleNodeParsed("A1 @B2", Intersection(a1, Intersect(b2)));
        AssertFormula.SingleNodeParsed("A1 \n@B2", Intersection(a1, Intersect(b2)));
        AssertFormula.SingleNodeParsed("(A1) @B2", Intersection(a1, Intersect(b2)));
        AssertFormula.SingleNodeParsed("A1 @Sheet1!B2", Intersection(a1, Intersect(sheetB2)));
        AssertFormula.SingleNodeParsed("SUM(A1 @B2)", new FunctionNode("SUM") { Children = [Intersection(a1, Intersect(b2))] });
    }

    [Fact]
    [Trait("Issue", "55")]
    public void Implicit_intersection_operator_before_second_operand_applies_to_text_before_next_union()
    {
        // The operator has a lower priority than a range and an intersection.
        var a1 = new ReferenceNode(new ReferenceArea(1, 1, A1));
        var c3 = new ReferenceNode(new ReferenceArea(3, 3, A1));
        var d4 = new ReferenceNode(new ReferenceArea(4, 4, A1));
        var b2C3 = new ReferenceNode(new ReferenceArea(new RowCol(2, 2, A1), new RowCol(3, 3, A1)));

        AssertFormula.SingleNodeParsed("A1:@B2:C3", Range(a1, Intersect(b2C3)));
        AssertFormula.SingleNodeParsed("A1:@C3 D4", Range(a1, Intersect(Intersection(c3, d4))));
        AssertFormula.SingleNodeParsed("A1 @B2:C3 D4", Intersection(a1, Intersect(Intersection(b2C3, d4))));
        AssertFormula.SingleNodeParsed("@A1:@C3", Intersect(Range(a1, Intersect(c3))));
        AssertFormula.SingleNodeParsed("A1:@C3,D4", new BinaryNode(BinaryOperation.Union, Range(a1, Intersect(c3)), d4));
        AssertFormula.SingleNodeParsed("@A1:@C3,D4", new BinaryNode(BinaryOperation.Union, Intersect(Range(a1, Intersect(c3))), d4));
    }

    [Fact]
    [Trait("Issue", "55")]
    public void Implicit_intersection_operator_before_value_is_parsed()
    {
        // Excel documents that the operator takes the first value of an array and returns a single value without a change.
        var a1 = new ReferenceNode(new ReferenceArea(1, 1, A1));
        var one = new ValueNode(1);
        var sum = new FunctionNode("SUM") { Children = [a1] };

        AssertFormula.SingleNodeParsed("@SUM(A1)", Intersect(sum));
        AssertFormula.SingleNodeParsed(" @ SUM(A1)", Intersect(sum));
        AssertFormula.SingleNodeParsed("@@SUM(A1)", Intersect(Intersect(sum)));
        AssertFormula.SingleNodeParsed("@Sheet1!F(1)", Intersect(new FunctionNode("Sheet1", "F") { Children = [one] }));
        AssertFormula.SingleNodeParsed("@[2]!F(1)", Intersect(new ExternalFunctionNode(2, null, "F") { Children = [one] }));
        AssertFormula.SingleNodeParsed("@{1,2}", Intersect(new ArrayNode(1, 2, [new ScalarValue(1), new ScalarValue(2)])));
        AssertFormula.SingleNodeParsed("@1", Intersect(one));
        AssertFormula.SingleNodeParsed("@\"a\"", Intersect(new ValueNode("Text", "a")));
        AssertFormula.SingleNodeParsed("@TRUE", Intersect(new ValueNode(true)));
        AssertFormula.SingleNodeParsed("@#N/A", Intersect(new ValueNode("Error", "#N/A")));
        AssertFormula.SingleNodeParsed("@(A1+1)", Intersect(new BinaryNode(BinaryOperation.Addition, a1, one)));
        AssertFormula.SingleNodeParsed("SUM(@SUM(A1),1)", new FunctionNode("SUM") { Children = [Intersect(sum), one] });
    }

    [Fact]
    [Trait("Issue", "55")]
    public void Implicit_intersection_operator_before_value_has_higher_priority_than_value_operators()
    {
        var two = new ValueNode(2);
        var sum = Intersect(new FunctionNode("SUM") { Children = [new ValueNode(1)] });

        AssertFormula.SingleNodeParsed("@SUM(1)%", new UnaryNode(UnaryOperation.Percent, sum));
        AssertFormula.SingleNodeParsed("-@SUM(1)", new UnaryNode(UnaryOperation.Minus, sum));
        AssertFormula.SingleNodeParsed("@SUM(1)^2", new BinaryNode(BinaryOperation.Power, sum, two));
        AssertFormula.SingleNodeParsed("2&@SUM(1)", new BinaryNode(BinaryOperation.Concat, two, sum));
    }

    [Theory]
    [Trait("Issue", "55")]
    [InlineData("A1:@SUM(A1)")]
    [InlineData("A1 @SUM(A1)")]
    [InlineData("A1,@SUM(A1)")]
    [InlineData("A1:@{1,2}")]
    [InlineData("A1:@1")]
    [InlineData("@SUM(A1):B2")]
    [InlineData("@SUM(A1) B2")]
    [InlineData("@SUM(A1),B2")]
    [InlineData("@SUM(A1)#")]
    [InlineData("@{1,2}:B2")]
    [InlineData("(@SUM(A1)) B2")]
    public void Implicit_intersection_of_value_is_not_operand_of_reference_operator(string formula)
    {
        // Excel accepts only references as operands of a range, an intersection, a union and a spill.
        Assert.Throws<ParsingException>(() => FormulaParser<ScalarValue, AstNode, Ctx>.CellFormulaA1(formula, new Ctx(), new F()));
    }

    [Theory]
    [Trait("Issue", "55")]
    [InlineData("@")]
    [InlineData("@@")]
    [InlineData("@)")]
    [InlineData("A1:@")]
    [InlineData("A1 @")]
    [InlineData("A1@")]
    [InlineData("A1@B2")] // The intersection needs a space.
    [InlineData("A1@ B2")]
    [InlineData("A1\n@B2")]
    [InlineData("1 @A1")]
    [InlineData("@-A1")] // A reference operator has a higher priority than the prefix `-`.
    [InlineData("@+A1")]
    [InlineData("@IFNA(A1,1)(5)")] // Excel refuses a call after the function.
    [InlineData("(@SUM(A1))(5)")]
    public void Implicit_intersection_operator_in_wrong_place_is_error(string formula)
    {
        Assert.Throws<ParsingException>(() => FormulaParser<ScalarValue, AstNode, Ctx>.CellFormulaA1(formula, new Ctx(), new F()));
    }

    [Theory]
    [Trait("Issue", "55")]
    [InlineData("A1:@B2")]
    [InlineData("A1:@B2:C3 D4")]
    [InlineData("A1 @B2")]
    [InlineData("@SUM(A1)")]
    [InlineData("@{1,2}")]
    [InlineData("@(A1) B1")]
    [InlineData("SUM(@SUM(A1),@(1+2),A1 @B2)")]
    public void Antlr_grammar_accepts_implicit_intersection_operator(string formula)
    {
        AssertFormula.CstParsed(formula);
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

    private static UnaryNode Intersect(AstNode operand) => new(UnaryOperation.ImplicitIntersection, operand);

    private static BinaryNode Range(AstNode left, AstNode right) => new(BinaryOperation.Range, left, right);

    private static BinaryNode Intersection(AstNode left, AstNode right) => new(BinaryOperation.Intersection, left, right);
}
