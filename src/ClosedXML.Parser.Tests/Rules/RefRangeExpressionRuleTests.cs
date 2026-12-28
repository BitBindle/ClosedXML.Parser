using ClosedXML.Parser.Rolex;

namespace ClosedXML.Parser.Tests.Rules;

public class RefRangeExpressionRuleTests
{
    [Theory]
    [MemberData(nameof(TestData))]
    public void Has_one_or_more_elements_separated_by_space(string formula, AstNode expectedNode)
    {
        AssertFormula.SingleNodeParsed(formula, expectedNode);
    }

    [Fact]
    public void Cell_are_not_mistakenly_recognized_as_3d_reference()
    {
        var formula = "A1:Sheet1!B2";
        var expectedNode = new BinaryNode(BinaryOperation.Range)
        {
            Children = new AstNode[]
            {
                new ReferenceNode(new ReferenceArea(1, 1, A1)),
                new SheetReferenceNode("Sheet1", new ReferenceArea(2, 2, A1))
            }
        };
        AssertFormula.SingleNodeParsed(formula, expectedNode);
    }

    [Fact]
    public void Columns_can_be_sheet_names_for_3d_reference()
    {
        // JAN and DEC are columns in A1 notation
        var formula = "JAN:DEC!B2";
        var expectedNode = new Reference3DNode("JAN", "DEC", new ReferenceArea(2, 2, A1));
        AssertFormula.SingleNodeParsed(formula, expectedNode);
    }

    [Theory]
    [MemberData(nameof(NamesWithTextOfColumn))]
    public void Range_can_start_with_a_name_that_has_the_text_of_a_column(string formula, AstNode expectedLast)
    {
        var expectedNode = new BinaryNode(BinaryOperation.Range, new NameNode("tax"), expectedLast);
        AssertFormula.SingleNodeParsed(formula, expectedNode);
    }

    public static IEnumerable<object[]> NamesWithTextOfColumn
    {
        get
        {
            var cell = new ReferenceNode(new ReferenceArea(3, 1, A1));
            yield return new object[] { "tax:A3", cell };
            yield return new object[] { "tax:$A$3", new ReferenceNode(new ReferenceArea(new RowCol(ReferenceAxisType.Absolute, 3, ReferenceAxisType.Absolute, 1, A1))) };
            yield return new object[] { "tax:INDEX(A3,1)", new FunctionNode("INDEX") { Children = new AstNode[] { cell, new ValueNode(1) } } };
            yield return new object[] { "tax:IF(A3,A3)", new FunctionNode("IF") { Children = new AstNode[] { cell, cell } } };
            yield return new object[] { "tax:XLOOKUP(1,A3,A3)", new FunctionNode("XLOOKUP") { Children = new AstNode[] { new ValueNode(1), cell, cell } } };
            yield return new object[] { "tax:last_cell", new NameNode("last_cell") };
            // The result of Excel is not known. The name of the table is longer than the text of a column, so the lexer reads a name.
            yield return new object[] { "tax:Sales[Amount]", new StructureReferenceNode("Sales", StructuredReferenceArea.None, "Amount", "Amount") };
        }
    }

    [Fact]
    public void Range_can_start_with_a_parameter_with_one_letter()
    {
        var a1 = new ReferenceNode(new ReferenceArea(1, 1, A1));
        var a3 = new ReferenceNode(new ReferenceArea(3, 1, A1));
        var sum = new FunctionNode("SUM") { Children = new AstNode[] { new BinaryNode(BinaryOperation.Range, new NameNode("a"), a3) } };
        var let = new FunctionNode("LET") { Children = new AstNode[] { new NameNode("a"), a1, sum } };

        AssertFormula.SingleNodeParsed("LET(a,A1,SUM(a:A3))", let);
    }

    [Fact]
    public void Range_in_r1c1_can_have_a_name_that_starts_with_the_text_of_a_column()
    {
        var column = new ReferenceNode(new ReferenceArea(new RowCol(ReferenceAxisType.None, 0, ReferenceAxisType.Absolute, 1, R1C1)));

        var node = FormulaParser<ScalarValue, AstNode, Ctx>.CellFormulaR1C1("C1:C2_x", new Ctx(), new F());

        Assert.Equal(new BinaryNode(BinaryOperation.Range, column, new NameNode("C2_x")), node);
    }

    [Theory]
    [InlineData("A:B")]
    [InlineData("SUM(A:B)")]
    [InlineData("A:B C:D")]
    [InlineData("A:B:C")]
    [InlineData("A:B*2")]
    [InlineData("$A:B")]
    public void Range_of_columns_stays_one_token(string formula)
    {
        Assert.Contains(RolexLexer.GetTokensA1(formula), token => token.SymbolId == Token.A1_SPAN_REFERENCE);
    }

    [Theory]
    [InlineData("$A:B3")]
    [InlineData("A:B(")]
    [InlineData("1:2A")]
    [InlineData("A:$B3x")]
    [InlineData("SUM(tax:tbl[Amount])")] // Excel for Windows refuses this formula.
    public void Text_after_a_range_of_columns_or_rows_is_an_error(string formula)
    {
        Assert.Throws<ParsingException>(() => FormulaParser<ScalarValue, AstNode, Ctx>.CellFormulaA1(formula, new Ctx(), new F()));
    }

    [Fact]
    public void Spill_has_higher_priority_than_range()
    {
        var expectedNode = new BinaryNode(BinaryOperation.Range)
        {
            Children = new AstNode[]
            {
                new ReferenceNode(new ReferenceArea(5, 1, A1)),
                new UnaryNode(UnaryOperation.SpillRange)
                {
                    Children = new AstNode[]
                    {
                        new NameNode("Name")
                    }
                }
            }
        };

        AssertFormula.SingleNodeParsed("A5:Name#", expectedNode);
    }

    [Theory]
    [Trait("Issue", "66")]
    [MemberData(nameof(SpillAfterTwoCells))]
    public void Spill_after_two_cells_applies_to_the_last_cell(string formula, AstNode expectedNode)
    {
        AssertFormula.SingleNodeParsed(formula, expectedNode);
    }

    [Fact]
    [Trait("Issue", "66")]
    public void Spill_after_two_cells_applies_to_the_last_cell_in_r1c1()
    {
        var first = new ReferenceNode(new ReferenceArea(new RowCol(ReferenceAxisType.Absolute, 1, ReferenceAxisType.Absolute, 1, R1C1)));
        var last = new ReferenceNode(new ReferenceArea(new RowCol(ReferenceAxisType.Absolute, 1, ReferenceAxisType.Absolute, 3, R1C1)));

        var node = FormulaParser<ScalarValue, AstNode, Ctx>.CellFormulaR1C1("R1C1:R1C3#", new Ctx(), new F());

        Assert.Equal(new BinaryNode(BinaryOperation.Range, first, new UnaryNode(UnaryOperation.SpillRange, last)), node);
    }

    [Fact]
    [Trait("Issue", "68")]
    public void Spill_after_two_cells_of_bang_reference_applies_to_the_last_cell_in_r1c1()
    {
        var first = new BangReferenceNode(new ReferenceArea(new RowCol(ReferenceAxisType.Absolute, 1, ReferenceAxisType.Absolute, 1, R1C1)));
        var last = new ReferenceNode(new ReferenceArea(new RowCol(ReferenceAxisType.Absolute, 1, ReferenceAxisType.Absolute, 3, R1C1)));

        var node = FormulaParser<ScalarValue, AstNode, Ctx>.CellFormulaR1C1("!R1C1:R1C3#", new Ctx(), new F());

        Assert.Equal(new BinaryNode(BinaryOperation.Range, first, new UnaryNode(UnaryOperation.SpillRange, last)), node);
    }

    [Theory]
    [Trait("Issue", "68")]
    [InlineData("!A1:C1")]
    [InlineData("!A1 : C1")]
    [InlineData("!A1:\nC1")]
    public void Bang_reference_with_two_cells_is_an_area(string formula)
    {
        var area = new BangReferenceNode(new ReferenceArea(new RowCol(1, 1, A1), new RowCol(1, 3, A1)));

        AssertFormula.SingleNodeParsed(formula, area);
        AssertFormula.SingleNodeParsed(formula + ":E5", new BinaryNode(BinaryOperation.Range, area, new ReferenceNode(new ReferenceArea(5, 5, A1))));
    }

    [Theory]
    [Trait("Issue", "68")]
    [MemberData(nameof(BangReferencesWithoutArea))]
    public void Colon_after_bang_reference_can_be_range_operator(string formula, AstNode expectedNode)
    {
        AssertFormula.SingleNodeParsed(formula, expectedNode);
    }

    // The last column or row of the range is not a cell, so it can't have a result with more than one cell.
    [Theory]
    [Trait("Issue", "68")]
    [InlineData("A:C#")]
    [InlineData("1:3#")]
    [InlineData("SUM($A:$C #)")]
    [InlineData("(A:C#)")]
    [InlineData("!A:C#")]
    [InlineData("!1:3#")]
    [InlineData("Sheet1!A:C#")]
    [InlineData("[1]Sheet1!1:3#")]
    [InlineData("JAN:DEC!A:C#")]
    [InlineData("#REF!A:C#")]
    [InlineData("A1:A:C#")]
    public void Spill_after_columns_or_rows_is_an_error(string formula)
    {
        AssertFormula.CheckParsingErrorContains(formula, "SPILL");
    }

    [Theory]
    [Trait("Issue", "68")]
    [InlineData("C1:C3#")]
    [InlineData("R2#")]
    [InlineData("!R1:R3#")]
    [InlineData("!C#")]
    public void Spill_after_columns_or_rows_is_an_error_in_r1c1(string formula)
    {
        Assert.Throws<ParsingException>(() => FormulaParser<ScalarValue, AstNode, Ctx>.CellFormulaR1C1(formula, new Ctx(), new F()));
    }

    [Theory]
    [Trait("Issue", "66")]
    [InlineData("SUM(A1:C1#)")]
    [InlineData("Sheet1!A1:C1 # B2")]
    [InlineData("JAN:DEC!A1:C1#")]
    [InlineData("!A1:C1#")]
    [InlineData("SUM(!A1:C3)")]
    public void Copy_keeps_the_spill_after_two_cells(string formula)
    {
        Assert.Equal(formula, FormulaConverter.ToA1(FormulaConverter.ToR1C1(formula, 1, 1), 1, 1));
    }

    public static IEnumerable<object[]> SpillAfterTwoCells
    {
        get
        {
            var a1 = new ReferenceArea(1, 1, A1);
            var spill = new UnaryNode(UnaryOperation.SpillRange, new ReferenceNode(new ReferenceArea(1, 3, A1)));
            yield return new object[] { "A1:C1#", new BinaryNode(BinaryOperation.Range, new ReferenceNode(a1), spill) };
            yield return new object[] { "A1:C1 #", new BinaryNode(BinaryOperation.Range, new ReferenceNode(a1), spill) };
            yield return new object[] { "Sheet1!A1:C1#", new BinaryNode(BinaryOperation.Range, new SheetReferenceNode("Sheet1", a1), spill) };
            yield return new object[] { "[1]Sheet1!A1:C1#", new BinaryNode(BinaryOperation.Range, new ExternalSheetReferenceNode(1, "Sheet1", a1), spill) };
            yield return new object[] { "JAN:DEC!A1:C1#", new BinaryNode(BinaryOperation.Range, new Reference3DNode("JAN", "DEC", a1), spill) };
            yield return new object[] { "!A1:C1#", new BinaryNode(BinaryOperation.Range, new BangReferenceNode(a1), spill) };
            yield return new object[] { "!A1 : C1 #", new BinaryNode(BinaryOperation.Range, new BangReferenceNode(a1), spill) };
            yield return new object[] { "#REF!A1:C1#", new BinaryNode(BinaryOperation.Range, new ValueNode("Error", "#REF!"), spill) };

            var b2 = new ReferenceArea(2, 2, A1);
            var range = new BinaryNode(BinaryOperation.Range, new ReferenceNode(a1), spill);
            yield return new object[] { "A1:C1# B2", new BinaryNode(BinaryOperation.Intersection, range, new ReferenceNode(b2)) };
            yield return new object[] { "A1:C1# Sheet2!B2", new BinaryNode(BinaryOperation.Intersection, range, new SheetReferenceNode("Sheet2", b2)) };
            yield return new object[] { "A1:C1# 'My Sheet'!B2", new BinaryNode(BinaryOperation.Intersection, range, new SheetReferenceNode("My Sheet", b2)) };

            var e5 = new ReferenceNode(new ReferenceArea(5, 5, A1));
            var a1B2 = new ReferenceNode(new ReferenceArea(new RowCol(1, 1, A1), new RowCol(2, 2, A1)));
            yield return new object[] { "A1:B2:C1#", new BinaryNode(BinaryOperation.Range, a1B2, spill) };
            yield return new object[] { "A1:C1#:E5", new BinaryNode(BinaryOperation.Range, range, e5) };

            // The text ` #` is the start of an error, so the two cells are an area.
            var area = new ReferenceNode(new ReferenceArea(new RowCol(1, 1, A1), new RowCol(1, 3, A1)));
            yield return new object[] { "A1:C1 #REF!", new BinaryNode(BinaryOperation.Intersection, area, new ValueNode("Error", "#REF!")) };
        }
    }

    public static IEnumerable<object[]> BangReferencesWithoutArea
    {
        get
        {
            var a1 = new ReferenceArea(1, 1, A1);
            var columns = new ReferenceArea(new RowCol(ReferenceAxisType.None, 0, ReferenceAxisType.Relative, 1, A1), new RowCol(ReferenceAxisType.None, 0, ReferenceAxisType.Relative, 2, A1));
            yield return new object[] { "!A:B:A1", new BinaryNode(BinaryOperation.Range, new BangReferenceNode(columns), new ReferenceNode(a1)) };
            yield return new object[] { "!#REF!:A1", new BinaryNode(BinaryOperation.Range, new ValueNode("Error", "#REF!"), new ReferenceNode(a1)) };
            yield return new object[] { "!A1:Sheet1!A1", new BinaryNode(BinaryOperation.Range, new BangReferenceNode(a1), new SheetReferenceNode("Sheet1", a1)) };
            yield return new object[] { "!A1:Name", new BinaryNode(BinaryOperation.Range, new BangReferenceNode(a1), new NameNode("Name")) };
        }
    }

    public static IEnumerable<object[]> TestData
    {
        get
        {
            // ref_range_expression : ref_atom_expression
            yield return new object[]
            {
                "A1",
                new ReferenceNode(new ReferenceArea(1, 1, A1))
            };

            // ref_range_expression : ref_atom_expression COLON ref_atom_expression
            yield return new object[]
            {
                "first:second",
                new BinaryNode(
                    BinaryOperation.Range,
                    new NameNode("first"),
                    new NameNode("second"))
            };

            // ref_range_expression : ref_atom_expression COLON ref_atom_expression COLON ref_atom_expression
            yield return new object[]
            {
                // Parser eats A1:B2 as a single token
                "#REF!:B1:last",
                new BinaryNode(
                    BinaryOperation.Range,
                    new BinaryNode(
                        BinaryOperation.Range,
                        new ValueNode("Error", "#REF!"),
                        new ReferenceNode(new ReferenceArea(1, 2, A1))),
                    new NameNode("last"))
            };

            // ref_range_expression : A1_CELL COLON NAME COLON A1_CELL
            yield return new object[]
            {
                "A5:B6C7:D8", // Make sure parser doesn't mistake first part of formula for area A5:B6
                new BinaryNode(
                    BinaryOperation.Range,
                    new BinaryNode(
                        BinaryOperation.Range,
                        new ReferenceNode(new ReferenceArea(5, 1, A1)),
                        new NameNode("B6C7")),
                    new ReferenceNode(new ReferenceArea(8, 4, A1)))
            };
        }
    }
}