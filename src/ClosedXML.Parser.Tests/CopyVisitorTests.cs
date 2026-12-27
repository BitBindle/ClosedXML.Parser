using System.Collections.ObjectModel;

namespace ClosedXML.Parser.Tests;

public class CopyVisitorTests
{
    [Theory]
    [Trait("Issue", "21")]
    [InlineData("SUM( A1 , 'Sheet 1'!B2 )")]
    [InlineData("{1,2;3,4}")]
    [InlineData("-( A1 )%")]
    [InlineData("Sheet1!F( 7 )")]
    [InlineData("[1]Sheet1!A1+[1]!Name")]
    [InlineData("A1:B2 C1")]
    [InlineData("IF(A1,SUM( B1 ),)")]
    [InlineData("RAND( )")]
    [InlineData("A1  [1]Sheet1!A1")]
    [InlineData("A1 [1]!name")]
    [InlineData("A1 : @ B2")]
    [InlineData("A1  @B2 C3,D4")]
    [InlineData(" @ SUM( A1 )%")]
    [InlineData("@{1,2}")]
    public void Formula_without_changes_keeps_original_text(string formula)
    {
        AssertChangesA1(formula, new RefModVisitor(), formula);
        AssertChangesA1(formula, new CopyVisitor(), formula);
    }

    // The text `R1C1` is a reference in the R1C1 notation, so the visitor also writes quotes for it.
    [Theory]
    [Trait("Issue", "73")]
    [InlineData("[1]!name+1", "EURUSD", "[1]!EURUSD+1")]
    [InlineData("[1]!name+1", "EURUSD,BID", "[1]!'EURUSD,BID'+1")]
    [InlineData("[1]!name+1", "It's", "[1]!'It''s'+1")]
    [InlineData("[1]!name+1", "R1C1", "[1]!'R1C1'+1")]
    [InlineData("[1]!R1C1+1", "R1C1", "[1]!'R1C1'+1")]
    [InlineData("[1]!name+1", "R2D2", "[1]!'R2D2'+1")]
    [InlineData("[1]!name+1", "R0C01", "[1]!R0C01+1")]
    [InlineData("[1]!name+1", "Price\u00A0USD", "[1]!'Price\u00A0USD'+1")]
    [InlineData("[1]!Price\u00A0USD+1", "Price\u00A0USD", "[1]!Price\u00A0USD+1")]
    [InlineData("[1]!'a b'+1", "EURUSD", "[1]!'EURUSD'+1")]
    public void New_name_of_an_item_gets_the_necessary_quotes(string formula, string newName, string expected)
    {
        Assert.Equal(expected, FormulaConverter.ModifyA1(formula, "Sheet", 1, 1, new RenameItemVisitor(newName)));
    }

    [Theory]
    [Trait("Issue", "54")]
    [Trait("Issue", "55")]
    [InlineData("A1  @B2 C3", "@B2 C3")]
    [InlineData("A1: @B2", "@B2")]
    [InlineData("A1 @ @B2", "@ @B2")]
    [InlineData("A1  [1]Sheet1!A1", "[1]Sheet1!A1")]
    [InlineData(" [1]Sheet1!A1 A1", "[1]Sheet1!A1")]
    public void Space_before_operand_is_not_part_of_its_range(string formula, string expectedOperand)
    {
        // The space is the text of the intersection operator, not of the operand.
        var visitor = new OperandVisitor();
        Assert.Equal(formula, FormulaConverter.ModifyA1(formula, "Sheet", 1, 1, visitor));
        Assert.Equal(expectedOperand, visitor.LastOperand);
    }

    [Theory]
    [Trait("Issue", "21")]
    [InlineData("a1+sum(b$2)", "A1+sum(B$2)")]
    [InlineData("sheet1!a1:b2", "sheet1!A1:B2")]
    public void Reference_is_written_in_upper_case(string formula, string expected)
    {
        // The visitor writes each reference again. Only the other text comes from the original.
        AssertChangesA1(formula, new RefModVisitor(), expected);
    }

    [Theory]
    [Trait("Issue", "21")]
    [InlineData("SUM(A1, B2) + C3", "SUM(D4, B2) + C3")]
    [InlineData("{1,2;3,4}+-(A1)", "{1,2;3,4}+-(D4)")]
    [InlineData("Sheet1!F( A1 )", "Sheet1!F( D4 )")]
    public void Changed_reference_changes_text_of_parent_nodes(string formula, string expected)
    {
        var visitor = new MoveA1Visitor();
        AssertChangesA1(formula, visitor, expected);
    }

    [Theory]
    [Trait("Issue", "21")]
    [InlineData("sum(A1, 2)", "TOTAL(A1, 2)")]
    [InlineData("sum()", "TOTAL()")]
    [InlineData("1+sum( 5 )", "1+TOTAL( 5 )")]
    public void New_function_name_is_kept_when_arguments_do_not_change(string formula, string expected)
    {
        AssertChangesA1(formula, new RenameFunctionVisitor(), expected);
    }

    [Theory]
    [Trait("Issue", "48")]
    [InlineData("LAMBDA( x, x+1 )( A1 )", "LAMBDA( x, x+1 )( D4 )")]
    [InlineData("LAMBDA(x,x+A1)(5)", "LAMBDA(x,x+D4)(5)")]
    [InlineData("F(A1)(B2)( A1, )()", "F(D4)(B2)( D4, )()")]
    [InlineData("F(1)( )(2)", "F(1)( )(2)")]
    [InlineData("( LAMBDA(x,x+A1) )( B2, A1 )(1)", "( LAMBDA(x,x+D4) )( B2, D4 )(1)")]
    [InlineData("SUM((A1)(A1):C3,1)", "SUM((D4)(D4):C3,1)")]
    public void Changed_reference_changes_text_of_lambda_call(string formula, string expected)
    {
        AssertChangesA1(formula, new MoveA1Visitor(), expected);
    }

    [Theory]
    [Trait("Issue", "32")]
    [InlineData("Table1[Col']]")]
    [InlineData("Table1[Col'[]")]
    [InlineData("Table1[It''s]")]
    [InlineData("Table1['#Total]")]
    [InlineData("Table1[[#Data],[a'#b]]")]
    [InlineData("Table1[[A']]:[B'[]]")]
    [InlineData("Table1[[#Headers],[#Data],[A']]:[B'#]]")]
    [InlineData("[Col']]")]
    [InlineData("[4]!Table1[Col']]")]
    public void Structure_reference_column_keeps_escape_ticks(string formula)
    {
        // The parser gives the visitor the column name without the escape ticks.
        AssertChangesA1(formula, new RefModVisitor(), formula);
    }

    [Theory]
    [Trait("Issue", "52")]
    [InlineData("T[[x:y]]", "T[[x:y]]")]
    [InlineData("T[[:]]", "T[[:]]")]
    [InlineData("T[A:]", "T[[A:]]")]
    [InlineData("T[[ x]]", "T[[ x]]")]
    [InlineData("T[[x ]]", "T[[x ]]")]
    [InlineData("[[ '#x ]]", "[[ '#x ]]")]
    [InlineData("T[[\n]]", "T[\n]")]
    [InlineData("T[[\r \n]]", "T[\r \n]")]
    [InlineData("[4]!T[[x:y]]", "[4]!T[[x:y]]")]
    [InlineData("T[[#Data],[ x:y]]", "T[[#Data],[ x:y]]")]
    [InlineData("T[[x:y]:[ z]]", "T[[x:y]:[ z]]")]
    // The other names do not need the inner brackets.
    [InlineData("T[[x]]", "T[x]")]
    [InlineData("T[[a, b.c]]", "T[a, b.c]")]
    [InlineData("T[[\nx\n]]", "T[\nx\n]")]
    [InlineData("T[ x ]", "T[x]")]
    [InlineData("T[]", "T[]")]
    public void Column_has_inner_brackets_if_the_parser_needs_them(string formula, string expected)
    {
        AssertChangesA1(formula, new RefModVisitor(), expected);
        AssertChangesA1(formula, new CopyVisitor(), expected);
        Assert.Equal(expected, FormulaConverter.ToR1C1(formula, 1, 1));
        Assert.Equal(expected, FormulaConverter.ToA1(formula, 1, 1));
        Assert.Equal(expected, FormulaConverter.ToA1(expected, 1, 1));
    }

    [Theory]
    [Trait("Issue", "61")]
    [InlineData("@'\nab'!C3", "@'\nab'!C3")]
    [InlineData("'\nab'!C3", "'\nab'!C3")]
    [InlineData("\n!C3", "'\n'!C3")]
    [InlineData("[1]\nab!C3", "'[1]\nab'!C3")]
    [InlineData("1+'\nab'!name", "1+'\nab'!name")]
    [InlineData("@'\nab'!F(1)", "@'\nab'!F(1)")]
    public void Sheet_name_that_starts_with_line_break_has_quotes(string formula, string expected)
    {
        AssertChangesA1(formula, new CopyVisitor(), expected);
        AssertChangesA1(formula, new RefModVisitor(), expected);
    }

    [Theory]
    [Trait("Issue", "53")]
    [InlineData("T[A] T[B]", "T[A] T[B]")]
    [InlineData("SUM(T[a] T[#Data])", "SUM(T[a] T[#Data])")]
    [InlineData("[A]  [B]", "[A]  [B]")]
    [InlineData("T[[A]] C1", "T[A] C1")]
    [InlineData("C1 [ [A] ]", "C1 [A]")]
    [InlineData("T[A:B]\n [[#Data],[A]]", "T[[A]:[B]]\n [[#Data],[A]]")]
    [InlineData("[4]!T[A] ([B] )", "[4]!T[A] ([B] )")]
    [InlineData("SUM( [A] , T[B] : T[C] )", "SUM( [A] , T[B] : T[C] )")]
    public void Whitespaces_around_a_structured_reference_stay(string formula, string expected)
    {
        // A space can be the intersection operator.
        AssertChangesA1(formula, new CopyVisitor(), expected);
        AssertChangesA1(expected, new CopyVisitor(), expected);
    }

    [Fact]
    [Trait("Issue", "53")]
    public void Space_between_changed_operands_stays()
    {
        // A space between two references is the intersection operator.
        var operands = new Dictionary<string, string>
        {
            { "A1", "D4" },
            { "A1:B2", "A1:B2" },
            { "A1#", "D4#" },
            { "(A1)", "(D4)" },
            { "( A1 )", "( D4 )" },
            { "1:2", "1:2" },
            { "INDEX(A1,1)", "INDEX(D4,1)" },
            { "INDEX( A1 , 1 )", "INDEX( D4 , 1 )" },
            { "Sheet1!A1", "New!D4" },
            { "Sheet1!A1:B2", "New!A1:B2" },
            { "Sheet1:Sheet2!A1", "New:Sheet2!D4" },
            { "[1]Sheet1!A1", "[1]Sheet1!D4" },
            { "[1]Sheet1:Sheet2!A1", "[1]Sheet1:Sheet2!D4" },
            { "!A1", "!D4" },
            { "#REF!", "#REF!" },
            { "#REF!A1", "#REF!" },
            { "!#REF!", "!#REF!" },
            { "Sheet1!#REF!", "New!#REF!" },
            { "Deleted!A1", "#REF!" },
            { "name", "name" },
            { "Sheet1!name", "New!name" },
            { "[1]!name", "[1]!name" },
            { "[1]Sheet1!name", "[1]Sheet1!name" },
            { "T[a]", "NewT[a]" },
            { "T[[a]:[b]]", "NewT[[a]:[b]]" },
            { "[a]", "[a]" },
            { "[1]!T[a]", "[1]!T[a]" },
        };

        var wrong = new List<string>();
        foreach (var (left, newLeft) in operands)
        {
            foreach (var (right, newRight) in operands)
            {
                // The lexer reads the text ` [1]` as a structured reference.
                if (right.StartsWith("[1]"))
                    continue;

                // The parser reads the text `name [a]` as a column of a table.
                if (left.EndsWith("name") && right == "[a]")
                    continue;

                foreach (var space in new[] { " ", "  ", " \n " })
                {
                    var formula = left + space + right;
                    var expected = newLeft + space + newRight;
                    var actual = Modify(formula, new ChangeAllVisitor());
                    if (actual != expected)
                        wrong.Add($"{formula} -> {actual}");

                    actual = Modify(formula, new CopyVisitor());
                    if (actual != formula)
                        wrong.Add($"Copy {formula} -> {actual}");
                }
            }
        }

        Assert.Empty(wrong);
    }

    [Theory]
    [Trait("Issue", "21")]
    [InlineData("[4]!SomeTable[Column]")]
    [InlineData("[4]!SomeTable[[#Data],[Col]]")]
    public void External_structure_reference_keeps_separator_after_book(string formula)
    {
        // The book prefix of a structure reference is [N]! and the text without the ! can't be parsed.
        AssertChangesA1(formula, new RefModVisitor(), formula);
    }

    [Fact]
    [Trait("Issue", "21")]
    public void Bang_name_without_changes_is_copy_of_original()
    {
        // The parser doesn't create a bang name, so call the visitor directly.
        const string formula = "!Name";
        var ctx = new ModContext(formula, "Sheet", 1, 1, isA1: true);

        var node = new CopyVisitor().BangName(ctx, new SymbolRange(0, 5), "Name");

        Assert.Equal(formula, node.ToString());
    }

    [Fact]
    [Trait("Issue", "21")]
    public void Text_between_child_ranges_is_copied_only_when_child_ranges_do_not_overlap()
    {
        // The parser never makes such ranges, but the visitor must not fail for them.
        const string formula = "A1+B1";
        var ctx = new ModContext(formula, "Sheet", 1, 1, isA1: true);
        var left = TransformedSymbol.CopyOriginal(formula, new SymbolRange(0, 4));
        var right = TransformedSymbol.CopyOriginal(formula, new SymbolRange(3, 5));

        var node = new CopyVisitor().BinaryNode(ctx, new SymbolRange(0, 4), BinaryOperation.Addition, left, right);

        Assert.Equal("A1+BB1", node.ToString());
    }

    [Fact]
    [Trait("Issue", "21")]
    public void Function_accepts_argument_list_of_any_type()
    {
        const string formula = "F(A1,B1)";
        var ctx = new ModContext(formula, "Sheet", 1, 1, isA1: true);
        var arguments = new ReadOnlyCollection<TransformedSymbol>(
        [
            TransformedSymbol.ToText(formula, new SymbolRange(2, 4), "C3"),
            TransformedSymbol.CopyOriginal(formula, new SymbolRange(5, 7)),
        ]);

        var node = new CopyVisitor().Function(ctx, new SymbolRange(0, 8), "F".AsSpan(), arguments);

        Assert.Equal("F(C3,B1)", node.ToString());
    }

    [Fact]
    [Trait("Issue", "21")]
    public void Long_formula_without_changes_allocates_memory_linear_to_its_length()
    {
        // Before, each node made a new text of its full subtree, so a chain of N references
        // allocated memory proportional to N * N. A formula 4 times longer must allocate about
        // 4 times more memory, not 16 times.
        var shortAllocated = AllocatedBytesForChain(500);
        var longAllocated = AllocatedBytesForChain(2000);

        Assert.True(longAllocated < 8 * shortAllocated, $"Allocated {shortAllocated} bytes for 500 references and {longAllocated} bytes for 2000 references.");
    }

    [Fact]
    [Trait("Issue", "21")]
    public void Child_symbol_of_other_formula_text_is_not_copied_from_parent_formula()
    {
        var visitor = new OtherFormulaReferenceVisitor("B1+B2");

        AssertChangesA1("A1+A2", visitor, "B1+B2");
    }

    [Fact]
    [Trait("Issue", "22")]
    public void Sheet_reference_with_long_sheet_name_is_written()
    {
        // A long sheet name does not fit in the stack buffer, so the visitor uses a heap buffer.
        var sheet = "'" + new string('x', 150) + " y''s'";
        AssertChangesA1(sheet + "!A1", new CopyVisitor(), sheet + "!A1");
        AssertChangesA1(sheet + "!A1+1", new MoveA1Visitor(), sheet + "!D4+1");
        AssertChangesA1(sheet + "!#REF!", new RefModVisitor(), sheet + "!#REF!");
    }

    [Fact]
    [Trait("Issue", "22")]
    public void Changed_bang_reference_and_cell_function_are_written()
    {
        AssertChangesA1("!A1+A1(1)", new MoveA1Visitor(), "!D4+A1(1)");
    }

    private static long AllocatedBytesForChain(int referenceCount)
    {
        var formula = string.Join("+", Enumerable.Range(1, referenceCount).Select(i => "A" + i));
        var visitor = new RefModVisitor();
        AssertChangesA1(formula, visitor, formula);

        var before = GC.GetAllocatedBytesForCurrentThread();
        AssertChangesA1(formula, visitor, formula);
        return GC.GetAllocatedBytesForCurrentThread() - before;
    }

    private static void AssertChangesA1(string formula, IAstFactory<TransformedSymbol, TransformedSymbol, ModContext> visitor, string expected)
    {
        Assert.Equal(expected, Modify(formula, visitor));
    }

    private static string Modify(string formula, IAstFactory<TransformedSymbol, TransformedSymbol, ModContext> visitor)
    {
        var ctx = new ModContext(formula, "Sheet", 1, 1, isA1: true);
        return FormulaParser<TransformedSymbol, TransformedSymbol, ModContext>.CellFormulaA1(formula, ctx, visitor).ToString();
    }

    private sealed class ChangeAllVisitor : RefModVisitor
    {
        internal override ReferenceArea? ModifyRef(ModContext ctx, ReferenceArea reference)
        {
            return reference.GetDisplayStringA1() == "A1" ? ReferenceParser.ParseA1("D4") : reference;
        }

        protected override ReadOnlySpan<char> ModifySheet(ModContext ctx, ReadOnlySpan<char> sheetName)
        {
            return sheetName switch { "Sheet1" => "New", "Deleted" => default, _ => sheetName };
        }

        protected override ReadOnlySpan<char> ModifyTable(ModContext ctx, ReadOnlySpan<char> table)
        {
            return table is "T" ? "NewT" : table;
        }
    }

    private class OperandVisitor : CopyVisitor
    {
        public string? LastOperand { get; private set; }

        public override TransformedSymbol Unary(ModContext ctx, SymbolRange range, UnaryOperation operation, TransformedSymbol node)
        {
            LastOperand = ctx.Formula.Substring(range.Start, range.Length);
            return base.Unary(ctx, range, operation, node);
        }

        public override TransformedSymbol ExternalSheetReference(ModContext ctx, SymbolRange range, int workbookIndex, ReadOnlySpan<char> sheet, ReferenceArea reference)
        {
            LastOperand = ctx.Formula.Substring(range.Start, range.Length);
            return base.ExternalSheetReference(ctx, range, workbookIndex, sheet, reference);
        }
    }

    private sealed class RenameItemVisitor(string newName) : CopyVisitor
    {
        public override TransformedSymbol ExternalName(ModContext ctx, SymbolRange range, int workbookIndex, ReadOnlySpan<char> name)
        {
            return base.ExternalName(ctx, range, workbookIndex, newName);
        }
    }

    private sealed class MoveA1Visitor : RefModVisitor
    {
        internal override ReferenceArea? ModifyRef(ModContext ctx, ReferenceArea reference)
        {
            return reference.GetDisplayStringA1() == "A1" ? ReferenceParser.ParseA1("D4") : reference;
        }
    }

    private sealed class OtherFormulaReferenceVisitor(string otherFormula) : CopyVisitor
    {
        public override TransformedSymbol Reference(ModContext ctx, SymbolRange range, ReferenceArea reference)
        {
            return TransformedSymbol.CopyOriginal(otherFormula, range);
        }
    }

    private sealed class RenameFunctionVisitor : RefModVisitor
    {
        protected override ReadOnlySpan<char> ModifyFunction(ModContext ctx, ReadOnlySpan<char> functionName)
        {
            return functionName.Equals("sum", StringComparison.Ordinal) ? "TOTAL" : functionName;
        }
    }
}
