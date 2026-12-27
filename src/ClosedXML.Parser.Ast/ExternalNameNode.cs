namespace ClosedXML.Parser;

public record ExternalNameNode(int WorkbookIndex, string Name) : AstNode
{
    public override string GetDisplayString(ReferenceStyle style)
    {
        // `ShouldQuote` does not check the characters that a sheet name can't have.
        var needsQuotes = NameUtils.ShouldQuote(Name) || Name.AsSpan().IndexOfAny("*/:[]'") >= 0 || Name.StartsWith('?');
        var name = needsQuotes ? '\'' + Name.Replace("'", "''") + '\'' : Name;
        return $"[{WorkbookIndex}]!{name}";
    }
}