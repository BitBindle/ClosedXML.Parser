namespace ClosedXML.Parser;

/// <summary>
/// Unary operations of a formula.
/// </summary>
/// <remarks>Range operations are always after number operations.</remarks>
public enum UnaryOperation
{
    /// <summary>Prefix plus operation.</summary>
    Plus,

    /// <summary>Prefix minus operation.</summary>
    Minus,

    /// <summary>Suffix percent operation.</summary>
    Percent,

    /// <summary>
    /// Prefix implicit intersection operation <c>@</c>. The operand is a reference, a constant, an array, a function
    /// call or an expression in braces.
    /// </summary>
    ImplicitIntersection,

    /// <summary>Suffix range spill operation.</summary>
    SpillRange,
}