namespace ClosedXML.Parser;

/// <summary>
/// A call of a lambda that a function returns. The first child is the function, the other children are the arguments.
/// </summary>
public record LambdaCallNode : AstNode
{
    public override string GetDisplayString(ReferenceStyle style) => "()";
}
