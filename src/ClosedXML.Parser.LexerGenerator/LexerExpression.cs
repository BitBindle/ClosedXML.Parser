namespace ClosedXML.Parser.LexerGenerator;

/// <summary>
/// The regular expression of a lexer rule.
/// </summary>
public abstract record LexerExpression
{
    /// <summary>One code point from inclusive ranges.</summary>
    public sealed record CodePoints(IReadOnlyList<(int First, int Last)> Ranges) : LexerExpression;

    public sealed record Sequence(IReadOnlyList<LexerExpression> Items) : LexerExpression;

    public sealed record Alternatives(IReadOnlyList<LexerExpression> Items) : LexerExpression;

    /// <summary><c>?</c>, <c>*</c> or <c>+</c> after an expression.</summary>
    public sealed record Repetition(LexerExpression Item, bool CanBeMissing, bool CanRepeat) : LexerExpression;

    public sealed record RuleReference(string Name) : LexerExpression;
}
