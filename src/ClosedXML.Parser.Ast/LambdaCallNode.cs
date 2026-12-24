namespace ClosedXML.Parser;

/// <summary>
/// A call of a lambda directly after an operand. The first child is the operand, e.g. a function. The other children are the arguments.
/// </summary>
public record LambdaCallNode : AstNode
{
    public override string GetDisplayString(ReferenceStyle style) => "()";
}
