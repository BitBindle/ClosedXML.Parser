namespace ClosedXML.Parser;

public record ExternalNameNode(int WorkbookIndex, string Name) : AstNode
{
    public override string GetDisplayString(ReferenceStyle style)
    {
        var name = NameUtils.ShouldQuote(Name) ? '\'' + Name.Replace("'", "''") + '\'' : Name;
        return $"[{WorkbookIndex}]!{name}";
    }
}