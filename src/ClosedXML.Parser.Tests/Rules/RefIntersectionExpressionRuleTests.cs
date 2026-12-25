namespace ClosedXML.Parser.Tests.Rules;

public class RefIntersectionExpressionRuleTests
{
    [Theory]
    [MemberData(nameof(TestCases))]
    public void Has_one_or_more_elements_separated_by_space(string formula, AstNode expectedNode)
    {
        AssertFormula.SingleNodeParsed(formula, expectedNode);
    }

    [Fact]
    public void Intersection_operator_has_lower_priority_than_implicit_intersection()
    {
        var expectedNode =
            new UnaryNode(
                UnaryOperation.ImplicitIntersection,
                new BinaryNode(
                    BinaryOperation.Intersection,
                    new ReferenceNode(new ReferenceArea(new RowCol(1,1, A1), new RowCol(10,1, A1))),
                    new ReferenceNode(new ReferenceArea(5, 1, A1))));
        AssertFormula.SingleNodeParsed("@A1:A10 A5", expectedNode);
    }

    [Theory]
    [MemberData(nameof(SpaceInOtherTokenTestCases))]
    public void Space_in_brace_or_error_token_is_intersection_operator(string formula, AstNode expectedNode)
    {
        // The tokens of braces and of the spill operator include the whitespaces around them.
        // The space of the operator is then not a separate SPACE token.
        AssertFormula.SingleNodeParsed(formula, expectedNode);
    }

    [Theory]
    [InlineData("A1 (B1)")]
    [InlineData("A1 #REF!")]
    public void Line_break_is_not_intersection_operator(string formulaWithSpace)
    {
        // The parser accepts only a space as the operator, not a line break.
        AssertFormula.CheckParsingErrorContains(formulaWithSpace.Replace(' ', '\n'), "wasn't parsed correctly");
    }

    [Fact]
    [Trait("Issue", "54")]
    public void Space_before_reference_to_different_workbook_is_not_part_of_structured_reference()
    {
        var a1 = new ReferenceArea(1, 1, A1);
        var cell = new ReferenceNode(a1);
        var externalCell = new ExternalSheetReferenceNode(1, "Sheet1", a1);

        AssertFormula.SingleNodeParsed(" [1]Sheet1!A1", externalCell);
        AssertFormula.SingleNodeParsed(" [1]!name", new ExternalNameNode(1, "name"));
        AssertFormula.SingleNodeParsed(" [1]!F()", new ExternalFunctionNode(1, null, "F"));
        AssertIntersection("A1 [1]Sheet1!A1", cell, externalCell);
        AssertIntersection("A1  \n [1]Sheet1!A1", cell, externalCell);
        AssertIntersection("name [1]Sheet1!A1", new NameNode("name"), externalCell);
        AssertIntersection("A1 [12]3!A1", cell, new ExternalSheetReferenceNode(12, "3", a1));
        AssertIntersection("A1 [1]S1:S2!A1", cell, new ExternalReference3DNode(1, "S1", "S2", a1));
        AssertIntersection("A1 [1]Sheet1!name", cell, new ExternalSheetNameNode(1, "Sheet1", "name"));
        AssertIntersection("A1 [1]!name", cell, new ExternalNameNode(1, "name"));
        AssertIntersection("A1 [1]!T[a]", cell, new ExternalStructureReferenceNode(1, "T", StructuredReferenceArea.None, "a", "a"));
        AssertIntersection("[1]!name [1]Sheet1!A1", new ExternalNameNode(1, "name"), externalCell);
        AssertIntersection("T[a] [1]Sheet1!A1", new StructureReferenceNode("T", StructuredReferenceArea.None, "a", "a"), externalCell);
        AssertIntersection("T [1]!name", new NameNode("T"), new ExternalNameNode(1, "name"));

        static void AssertIntersection(string formula, AstNode left, AstNode right)
        {
            AssertFormula.SingleNodeParsed(formula, new BinaryNode(BinaryOperation.Intersection, left, right));
        }
    }

    [Fact]
    [Trait("Issue", "54")]
    public void Digits_in_brackets_after_space_are_column_without_sheet_name_directly_after_them()
    {
        var a1 = new ReferenceNode(new ReferenceArea(1, 1, A1));
        var column = new StructureReferenceNode("T", StructuredReferenceArea.None, "1", "1");
        var localColumn = new StructureReferenceNode(null, StructuredReferenceArea.None, "1", "1");

        AssertFormula.SingleNodeParsed(" [1]", localColumn);
        AssertFormula.SingleNodeParsed("T [1]", column);
        AssertFormula.SingleNodeParsed("T [ [1] ]", column);
        AssertFormula.SingleNodeParsed("T [1] A1", new BinaryNode(BinaryOperation.Intersection, column, a1));
        AssertFormula.SingleNodeParsed("T [1]:A1", new BinaryNode(BinaryOperation.Range, column, a1));
        AssertFormula.SingleNodeParsed("A1 [1]", new BinaryNode(BinaryOperation.Intersection, a1, localColumn));

        // The line break and the colon can also be the start of `[1]\n:Sheet1!`.
        AssertFormula.SingleNodeParsed(" [1]\n:Sheet1!A1", new BinaryNode(BinaryOperation.Range, localColumn, new SheetReferenceNode("Sheet1", new ReferenceArea(1, 1, A1))));
    }

    [Fact]
    [Trait("Issue", "58")]
    public void Sheet_name_after_workbook_index_can_start_with_line_break_after_space()
    {
        var a1 = new ReferenceArea(1, 1, A1);
        var b1 = new ReferenceArea(1, 2, A1);
        var cell = new ReferenceNode(a1);
        var errorAndCell = new BinaryNode(BinaryOperation.Intersection, cell, new ValueNode("Error", "#REF!"));

        foreach (var (text, left) in new (string, AstNode)[] { ("A1", cell), ("A1 #REF!", errorAndCell) })
        {
            AssertIntersection(text + " [1]\nab!B1", left, new ExternalSheetReferenceNode(1, "\nab", b1));
            AssertIntersection(text + " [1]\n!B1", left, new ExternalSheetReferenceNode(1, "\n", b1));
            AssertIntersection(text + " [1]\na:b!B1", left, new ExternalReference3DNode(1, "\na", "b", b1));

            // The colon after the line break is the range operator, not a part of `[1]\n:Sheet1!`.
            var column = new StructureReferenceNode(null, StructuredReferenceArea.None, "1", "1");
            AssertIntersection(text + " [1]\n:Sheet1!A1", left, new BinaryNode(BinaryOperation.Range, column, new SheetReferenceNode("Sheet1", a1)));
        }

        static void AssertIntersection(string formula, AstNode left, AstNode right)
        {
            AssertFormula.SingleNodeParsed(formula, new BinaryNode(BinaryOperation.Intersection, left, right));
        }
    }

    [Theory]
    [Trait("Issue", "54")]
    [InlineData("T[1]!name")]
    [InlineData("T[1]Sheet1!A1")]
    [InlineData("A1\n[1]Sheet1!A1")] // Only a space is the operator.
    [InlineData("\n[1]Sheet1!A1")]
    [InlineData("A1 [1 ]Sheet1!A1")]
    [InlineData("A1 [x]Sheet1!A1")]
    [InlineData("A1 [1]!A1")]
    [InlineData("1 [1]Sheet1!A1")]
    public void Text_in_brackets_before_sheet_name_is_error(string formula)
    {
        Assert.Throws<ParsingException>(() => FormulaParser<ScalarValue, AstNode, Ctx>.CellFormulaA1(formula, new Ctx(), new F()));
    }

    public static IEnumerable<object[]> SpaceInOtherTokenTestCases
    {
        get
        {
            var a1C3 = new ReferenceNode(new ReferenceArea(new RowCol(1, 1, A1), new RowCol(3, 3, A1)));
            var b2D4 = new ReferenceNode(new ReferenceArea(new RowCol(2, 2, A1), new RowCol(4, 4, A1)));
            var a1 = new ReferenceNode(new ReferenceArea(1, 1, A1));
            var b1 = new ReferenceNode(new ReferenceArea(1, 2, A1));
            var refError = new ValueNode("Error", "#REF!");

            // CLOSE_BRACE takes the space.
            yield return new object[]
            {
                "(A1:C3) (B2:D4)",
                new BinaryNode(BinaryOperation.Intersection, a1C3, b2D4)
            };

            // OPEN_BRACE takes the space.
            yield return new object[]
            {
                "A1:C3 (A1,B1)",
                new BinaryNode(BinaryOperation.Intersection, a1C3, new BinaryNode(BinaryOperation.Union, a1, b1))
            };

            // A union in braces as the left operand.
            yield return new object[]
            {
                "(A1,B1) B2:D4",
                new BinaryNode(BinaryOperation.Intersection, new BinaryNode(BinaryOperation.Union, a1, b1), b2D4)
            };

            // A function call as the left operand.
            yield return new object[]
            {
                "IF(TRUE,A1:C3) B2:D4",
                new BinaryNode(BinaryOperation.Intersection,
                    new FunctionNode("IF") { Children = new AstNode[] { new ValueNode(true), a1C3 } },
                    b2D4)
            };

            // A function call as each operand.
            yield return new object[]
            {
                "INDEX(A1:C3,1) INDEX(B2:D4,1)",
                new BinaryNode(BinaryOperation.Intersection,
                    new FunctionNode("INDEX") { Children = new AstNode[] { a1C3, new ValueNode(1) } },
                    new FunctionNode("INDEX") { Children = new AstNode[] { b2D4, new ValueNode(1) } })
            };

            // Three operands, where the braces take both spaces.
            yield return new object[]
            {
                "A1 (B1) A1:C3",
                new BinaryNode(BinaryOperation.Intersection,
                    new BinaryNode(BinaryOperation.Intersection, a1, b1),
                    a1C3)
            };

            // A function name cannot have a space before `(`, thus a name and braces are two operands.
            yield return new object[]
            {
                "FOO (A1)",
                new BinaryNode(BinaryOperation.Intersection, new NameNode("FOO"), a1)
            };

            // INTRA_TABLE_REFERENCE takes the space.
            yield return new object[]
            {
                "Table[Column] A1",
                new BinaryNode(BinaryOperation.Intersection,
                    new StructureReferenceNode("Table", StructuredReferenceArea.None, "Column", "Column"),
                    a1)
            };

            // The spill operator can also include the space before the error.
            yield return new object[]
            {
                "A1:C3 #REF!",
                new BinaryNode(BinaryOperation.Intersection, a1C3, refError)
            };

            yield return new object[]
            {
                "A1 #ref! B1",
                new BinaryNode(BinaryOperation.Intersection,
                    new BinaryNode(BinaryOperation.Intersection, a1, refError),
                    b1)
            };

            // A reference of a deleted sheet is a part of the error.
            yield return new object[]
            {
                "A1 #REF!A1:C3",
                new BinaryNode(BinaryOperation.Intersection, a1, refError)
            };

            yield return new object[]
            {
                "A1 # #REF!",
                new BinaryNode(BinaryOperation.Intersection, new UnaryNode(UnaryOperation.SpillRange, a1), refError)
            };

            // A `#` that is not the start of an error is a spill operator, also after a space.
            yield return new object[]
            {
                "A1 # B1",
                new BinaryNode(BinaryOperation.Intersection, new UnaryNode(UnaryOperation.SpillRange, a1), b1)
            };

            // A spill operator without a space before it stays a spill operator.
            yield return new object[]
            {
                "A1# B1",
                new BinaryNode(BinaryOperation.Intersection, new UnaryNode(UnaryOperation.SpillRange, a1), b1)
            };
        }
    }

    public static IEnumerable<object[]> TestCases
    {
        get
        {
            // ref_intersection_expression : ref_range_expression
            yield return new object[]
            {
                "A1",
                new ReferenceNode(new ReferenceArea(1, 1, A1))
            };

            // ref_intersection_expression : ref_range_expression SPACE ref_range_expression
            yield return new object[]
            {
                "A1 A2",
                new BinaryNode(BinaryOperation.Intersection,
                    new ReferenceNode(new ReferenceArea(1, 1, A1)),
                    new ReferenceNode(new ReferenceArea(2, 1, A1)))
            };

            // ref_intersection_expression : ref_range_expression SPACE ref_range_expression
            yield return new object[]
            {
                " A1   A2   A3  ",
                new BinaryNode(BinaryOperation.Intersection,
                    new BinaryNode(BinaryOperation.Intersection,
                        new ReferenceNode(new ReferenceArea(1, 1, A1)),
                        new ReferenceNode(new ReferenceArea(2, 1, A1))),
                    new ReferenceNode(new ReferenceArea(3, 1, A1)))
            };
        }
    }
}