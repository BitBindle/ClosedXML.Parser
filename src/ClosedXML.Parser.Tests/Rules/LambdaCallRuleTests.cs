namespace ClosedXML.Parser.Tests.Rules;

[Trait("Issue", "48")]
public class LambdaCallRuleTests
{
    private static readonly AstNode One = new ValueNode(1);
    private static readonly AstNode Two = new ValueNode(2);
    private static readonly AstNode CellA1 = new ReferenceNode(new ReferenceArea(new RowCol(1, 1, A1)));

    public static TheoryData<string, AstNode> FunctionCalls => new()
    {
        { "F(1)", Function("F", One) },
        { "IF(1)", Function("IF", One) },
        { "XLOOKUP(1)", Function("XLOOKUP", One) },
        { "Sheet!F(1)", new FunctionNode("Sheet", "F") { Children = [One] } },
        { "[2]Sheet!F(1)", new ExternalFunctionNode(2, "Sheet", "F") { Children = [One] } },
        { "[2]!F(1)", new ExternalFunctionNode(2, null, "F") { Children = [One] } },
        { "B$3(1)", new CellFunctionNode(new RowCol(true, 3, false, 2, A1)) { Children = [One] } },
        { "LAMBDA(x,x+1)", Function("LAMBDA", new NameNode("x"), new BinaryNode(BinaryOperation.Addition, new NameNode("x"), One)) },
    };

    [Theory]
    [MemberData(nameof(FunctionCalls))]
    public void Call_can_follow_function_call(string functionCall, AstNode function)
    {
        AssertParsed($"{functionCall}(2)", Call(function, Two));
        AssertParsed($"{functionCall}()", Call(function));
        AssertParsed($"{functionCall}( 2 , A1 )", Call(function, Two, CellA1));
        AssertParsed($"{functionCall}\n(2)", Call(function, Two));
        AssertParsed($"{functionCall}(1)(2)", Call(Call(function, One), Two));
        AssertParsed($"SUM({functionCall}(2),1)", Function("SUM", Call(function, Two), One));
        AssertParsed($"({functionCall}(2))", Call(function, Two));
        AssertParsed($"-{functionCall}(2)%", new UnaryNode(UnaryOperation.Percent, new UnaryNode(UnaryOperation.Minus, Call(function, Two))));
        AssertParsed($"1+{functionCall}(2)", new BinaryNode(BinaryOperation.Addition, One, Call(function, Two)));
    }

    [Fact]
    public void Call_after_ref_function_is_operand_of_reference_operator()
    {
        var call = Call(Function("IF", One), Two);
        AssertParsed("IF(1)(2):A1", new BinaryNode(BinaryOperation.Range, call, CellA1));
        AssertParsed("A1 IF(1)(2)", new BinaryNode(BinaryOperation.Intersection, CellA1, call));
    }

    [Theory]
    [InlineData("IF(1) (A1)")]
    [InlineData("IF(1)\n (A1)")]
    public void Space_after_ref_function_is_intersection(string formula)
    {
        AssertParsed(formula, new BinaryNode(BinaryOperation.Intersection, Function("IF", One), CellA1));
    }

    [Theory]
    [InlineData("F(1) (2)")]
    [InlineData("LAMBDA(x,x) (2)")]
    [InlineData("A1:B2(1)(2)")]
    [InlineData("(A1)(2)")]
    [InlineData("1(2)")]
    [InlineData("F(1)(2")]
    public void Other_text_is_not_a_call(string formula)
    {
        Assert.Throws<ParsingException>(() => FormulaParser<ScalarValue, AstNode, Ctx>.CellFormulaA1(formula, new Ctx(), new F()));
    }

    [Fact]
    public void Display_text_of_call_node_is_the_braces()
    {
        Assert.Equal("()", Call(Function("F"), One).GetDisplayString(A1));
    }

    [Theory]
    [InlineData("F({1,2;3,4})({\"a\",TRUE,#N/A,#REF!,-1})")]
    [InlineData("F(Table[Column])([Column],[1]!Table[Column])")]
    [InlineData("F(Sheet!A1,Jan:Feb!A1)([1]Sheet!A1,[1]Jan:Feb!A1,!A1)")]
    [InlineData("F(Name,A1#)(Sheet!Name,[1]!Name)")]
    [InlineData("F(A:B,1:2)(@A1,(A1,B2),#REF!A1)")]
    [InlineData("F(1<2,3&4)(5^6*7/8,9%,+1,,)")]
    public void Grammar_reads_each_type_of_argument(string formula)
    {
        AssertFormula.CstParsed(formula);
        FormulaParser<ScalarValue, AstNode, Ctx>.CellFormulaA1(formula, new Ctx(), new F());
    }

    private static LambdaCallNode Call(AstNode function, params AstNode[] args) => new() { Children = [function, .. args] };

    private static FunctionNode Function(string name, params AstNode[] args) => new(name) { Children = args };

    private static void AssertParsed(string formula, AstNode expected)
    {
        AssertFormula.SingleNodeParsed(formula, expected);
        AssertFormula.CstParsed(formula);
    }
}
