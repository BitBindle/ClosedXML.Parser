namespace ClosedXML.Parser.Tests.Rules;

public class StructureReferenceRuleTests
{
    [Theory]
    [MemberData(nameof(TestCases))]
    public void Structure_reference_is_parsed_to_a_node(string formula, AstNode expectedNode)
    {
        AssertFormula.SingleNodeParsed(formula, expectedNode);
    }

    [Theory]
    [Trait("Issue", "32")]
    [InlineData("[[#Data],[#Totals]]", StructuredReferenceArea.Data | StructuredReferenceArea.Totals)]
    [InlineData("[ [#Headers] , [#Data] ]", StructuredReferenceArea.Headers | StructuredReferenceArea.Data)]
    [InlineData("[[#All]]", StructuredReferenceArea.All)]
    [InlineData("Table1[[#Headers],[#Data]]", StructuredReferenceArea.Headers | StructuredReferenceArea.Data)]
    public void Keyword_list_without_column_is_parsed(string formula, StructuredReferenceArea area)
    {
        // After the keywords, the end bracket can follow without a comma and a column.
        var table = formula.StartsWith("Table1") ? "Table1" : null;
        AssertFormula.SingleNodeParsed(formula, new StructureReferenceNode(table, area, null, null));
    }

    [Theory]
    [Trait("Issue", "32")]
    [InlineData("[Column]")]
    [InlineData("[]")]
    [InlineData("[#Totals]")]
    [InlineData("SomeTable[#This Row]")]
    [InlineData("SomeTable[[#Data],[#Totals]]")]
    [InlineData("SomeTable[[#Headers],[#Data],[Col]]")]
    [InlineData("SomeTable[Column]")]
    [InlineData("SomeTable[[#Data],[First]:[Last]]")]
    [InlineData("SomeTable[[First]:[Last]]")]
    [InlineData("SomeTable[[#This Row],[Col]]")]
    [InlineData("SomeTable[Col']]")]
    [InlineData("SomeTable[[A'[]:[B'#]]")]
    [InlineData("SomeTable[It''s]")]
    [InlineData("[4]!SomeTable[Column]")]
    [InlineData("[4]!SomeTable[]")]
    [InlineData("[4]!SomeTable[[#All],[Col']]]")]
    [InlineData("SomeTable[[x:y]]")]
    [InlineData("SomeTable[[ x]]")]
    [InlineData("[[x ]]")]
    [InlineData("[\n]")]
    [InlineData("SomeTable[[#Data],[x:y]:[ z]]")]
    public void Display_string_of_structure_reference_is_the_formula(string formula)
    {
        var node = FormulaParser<ScalarValue, AstNode, Ctx>.CellFormulaA1(formula, new Ctx(), new F());

        Assert.Equal(formula, node.GetDisplayString(ReferenceStyle.A1));
    }

    // A colon does not have an escape tick, so only the brackets show that it is a part of the name.
    [Theory]
    [Trait("Issue", "52")]
    [InlineData("T[[x:y]]", "x:y", "x:y")]
    [InlineData("T[[#Data],[x:y]]", "x:y", "x:y", StructuredReferenceArea.Data)]
    [InlineData("T[[x:y]:[B]]", "x:y", "B")]
    [InlineData("T[[B]:[x:y]]", "B", "x:y")]
    [InlineData("T[[x:y]:B]", "x:y", "B")]
    [InlineData("T[B:[x:y]]", "B", "x:y")]
    [InlineData("T[[A:]:[:B]]", "A:", ":B")]
    [InlineData("T[[:]]", ":", ":")]
    [InlineData("T[['[a:b']]]", "[a:b]", "[a:b]")]
    // Whitespaces can be around the colon of a range with brackets.
    [InlineData("T[[A] :[B]]", "A", "B")]
    [InlineData("T[[A]: [B]]", "A", "B")]
    [InlineData("T[A: [B]]", "A", "B")]
    [InlineData("T[ [#Data] , [A] : [B] ]", "A", "B", StructuredReferenceArea.Data)]
    // Without brackets, the first colon that can separate two columns makes a range.
    [InlineData("T[x:y]", "x", "y")]
    [InlineData("T[x:y:z]", "x", "y:z")]
    [InlineData("T[[A]:B:C]", "A", "B:C")]
    [InlineData("T[x:y:[z]]", "x:y", "z")]
    [InlineData("T['[x'':y'#]", "[x'", "y#")]
    // A name without brackets can start with a tick, also after a keyword.
    [InlineData("T['#]", "#", "#")]
    [InlineData("T[[#This Row],'#]", "#", "#", StructuredReferenceArea.ThisRow)]
    [InlineData("T[[#This Row],'#a]", "#a", "#a", StructuredReferenceArea.ThisRow)]
    [InlineData("T[[#This Row], '#All:'[b]", "#All", "[b", StructuredReferenceArea.ThisRow)]
    [InlineData("T[[#Headers],[#Data],'''#:['#]]", "'#", "#", StructuredReferenceArea.Headers | StructuredReferenceArea.Data)]
    // A simple column name is not empty and has no space at the start or the end.
    [InlineData("T[:B]", ":B", ":B")]
    [InlineData("T[A:]", "A:", "A:")]
    [InlineData("T[A :B]", "A :B", "A :B")]
    [InlineData("T[A: B]", "A: B", "A: B")]
    // The spaces belong to the outer brackets, but in inner brackets they belong to the name.
    [InlineData("T[ x ]", "x", "x")]
    [InlineData("T[x ]", "x", "x")]
    [InlineData("T[[#Data], A:B ]", "A", "B", StructuredReferenceArea.Data)]
    [InlineData("T[[ x ]]", " x ", " x ")]
    [InlineData("T[ [x] ]", "x", "x")]
    // A line break is a character of a simple column name.
    [InlineData("T[\nx\n]", "\nx\n", "\nx\n")]
    [InlineData("T[\n]", "\n", "\n")]
    [InlineData("T[\r\n:B]", "\r\n", "B")]
    [InlineData("T[[\nx]]", "\nx", "\nx")]
    [InlineData("T[[#This Row],\n[\nSales]]", "\nSales", "\nSales", StructuredReferenceArea.ThisRow)]
    // The whitespaces after a comma, and after an outer bracket with a space, are not a part of the name.
    [InlineData("T[[#This Row],\nSales]", "Sales", "Sales", StructuredReferenceArea.ThisRow)]
    [InlineData("T[[#Headers],\n[#Data] ,\r\n Sales]", "Sales", "Sales", StructuredReferenceArea.Headers | StructuredReferenceArea.Data)]
    [InlineData("T[ \nx]", "x", "x")]
    [InlineData("T[ \r\n x:y]", "x", "y")]
    [InlineData("T[\n[x]]", "x", "x")]
    // Whitespaces can be before the bracket.
    [InlineData("T [[A]]", "A", "A")]
    public void Columns_are_read_as_in_the_grammar(string formula, string firstColumn, string lastColumn, StructuredReferenceArea area = StructuredReferenceArea.None)
    {
        AssertFormula.SingleNodeParsed(formula, new StructureReferenceNode("T", area, firstColumn, lastColumn));
    }

    [Theory]
    [Trait("Issue", "52")]
    [InlineData("T[ ]")]
    [InlineData("[ ]")]
    [InlineData("[4]!T[  ]")]
    [InlineData("T[[ ]]")]
    [InlineData("T[ \n]")]
    [InlineData("T[[#Data],\n]")]
    [InlineData("T[[A]: B]")]
    [InlineData("T[[A]:]")]
    [InlineData("T[[A]: ]")]
    [InlineData("T[[A][B]]")]
    [InlineData("T[[A]'']")]
    [InlineData("T[A[B]]")]
    [InlineData("T[A :[B]]")]
    [InlineData("T[:[B]]")]
    [InlineData("T[A[ :]]")]
    // A tick must be directly before the character.
    [InlineData("T[a' ]]")]
    [InlineData("T[[a' [b]]")]
    public void Text_that_is_not_in_the_grammar_is_a_parsing_error(string formula)
    {
        AssertFormula.CheckParsingErrorContains(formula, "");
    }

    [Theory]
    [Trait("Issue", "52")]
    [InlineData("", 5)]
    [InlineData("[#This Row],", 4)]
    [InlineData("[#Headers],[#Data],", 4)]
    [InlineData("[a]:", 4)]
    public void Short_texts_give_a_parsing_error_or_keep_their_columns(string start, int maxLength)
    {
        // All texts of up to the maximum length with these characters.
        const string chars = "[]': #a";
        var visitor = new CopyVisitor();
        var parsedCount = 0;
        for (var length = 1; length <= maxLength; length++)
        {
            for (var number = 0; number < (int)Math.Pow(chars.Length, length); number++)
            {
                var text = new char[length];
                for (int i = 0, rest = number; i < length; i++, rest /= chars.Length)
                    text[i] = chars[rest % chars.Length];

                var formula = $"T[{start}{new string(text)}]";
                AstNode node;
                try
                {
                    node = Parse(formula);
                }
                catch (ParsingException)
                {
                    continue;
                }

                parsedCount++;
                var copy = FormulaConverter.ModifyA1(formula, "Sheet", 1, 1, visitor);
                Assert.True(node.Equals(Parse(copy)), $"{formula} -> {copy}");
                if (node is StructureReferenceNode)
                    Assert.True(node.Equals(Parse(node.GetDisplayString(ReferenceStyle.A1))), $"{formula} -> {node.GetDisplayString(ReferenceStyle.A1)}");

                Assert.DoesNotContain(AssertFormula.GetAntlrTokens(formula), token => token.SymbolId == Token.ErrorSymbolId);
            }
        }

        Assert.True(parsedCount > 100);

        static AstNode Parse(string formula) => FormulaParser<ScalarValue, AstNode, Ctx>.CellFormulaA1(formula, new Ctx(), new F());
    }

    public static IEnumerable<object[]> TestCases
    {
        get
        {
            // structure_reference : INTRA_TABLE_REFERENCE
            yield return new object[]
            {
                "[Column]",
                new StructureReferenceNode(null, StructuredReferenceArea.None, "Column", "Column")
            };

            yield return new object[]
            {
                "[#Totals]",
                new StructureReferenceNode(null, StructuredReferenceArea.Totals, null, null)
            };

            yield return new object[]
            {
                "[]",
                new StructureReferenceNode(null, StructuredReferenceArea.None, null, null)
            };

            yield return new object[]
            {
                "[[#Data],[First Column]:[Last Column]]",
                new StructureReferenceNode(null, StructuredReferenceArea.Data, "First Column", "Last Column")
            };

            // structure_reference : NAME INTRA_TABLE_REFERENCE
            yield return new object[]
            {
                "SomeTable[Column]",
                new StructureReferenceNode("SomeTable", StructuredReferenceArea.None, "Column", "Column")
            };

            // structure_reference: BOOK_PREFIX NAME INTRA_TABLE_REFERENCE
            yield return new object[]
            {
                "[4]!SomeTable[Column]",
                new ExternalStructureReferenceNode(4, "SomeTable", StructuredReferenceArea.None, "Column", "Column")
            };
        }
    }
}