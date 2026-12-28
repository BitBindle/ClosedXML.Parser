using System;
using System.Collections.Generic;
using ClosedXML.Parser.Rolex;

namespace ClosedXML.Parser;

/// <summary>
/// Convert between <em>A1</em> and <em>R1C1</em> style formulas.
/// </summary>
public static class FormulaConverter
{
    private const string PARAMETER_PREFIX = "_xlpm.";
    private static readonly TextVisitorR1C1 s_visitorR1C1 = new();
    private static readonly TextVisitorA1 s_visitorA1 = new();

    /// <summary>
    /// Convert a formula in <em>A1</em> form to the <em>R1C1</em> form.
    /// </summary>
    /// <remarks>
    /// A name such as <c>c</c> or <c>r</c> is a reference in the <em>R1C1</em> form. Excel accepts it only for a parameter of <c>LET</c>
    /// or <c>LAMBDA</c>. The method adds the prefix <c>_xlpm.</c> that this parameter has in a file, for example <c>_xlpm.c</c>.
    /// </remarks>
    /// <param name="formulaA1">Formula text.</param>
    /// <param name="row">The row origin of R1C1, from 1 to 1048576.</param>
    /// <param name="col">The column origin of R1C1, from 1 to 16384.</param>
    /// <returns>Formula converted to R1C1.</returns>
    /// <exception cref="ParsingException">The formula is not parseable.</exception>
    public static string ToR1C1(string formulaA1, int row, int col)
    {
        var ctx = new ModContext(formulaA1, string.Empty, row, col, isA1: true);
        var transformedFormula = FormulaParser<TransformedSymbol, TransformedSymbol, ModContext>.CellFormulaA1(formulaA1, ctx, s_visitorR1C1);
        return Normalize(transformedFormula, formulaA1);
    }

    /// <summary>
    /// Convert a formula in <em>R1C1</em> form to the <em>A1</em> form.
    /// </summary>
    /// <param name="formulaR1C1">Formula text in R1C1.</param>
    /// <param name="row">The row origin of R1C1, from 1 to 1048576.</param>
    /// <param name="col">The column origin of R1C1, from 1 to 16384.</param>
    /// <returns>Formula converted to A1.</returns>
    /// <exception cref="ParsingException">The formula is not parseable.</exception>
    public static string ToA1(string formulaR1C1, int row, int col)
    {
        var ctx = new ModContext(formulaR1C1, string.Empty, row, col, isA1: false);
        var transformedFormula = FormulaParser<TransformedSymbol, TransformedSymbol, ModContext>.CellFormulaR1C1(formulaR1C1, ctx, s_visitorA1);
        return Normalize(transformedFormula, formulaR1C1);
    }

    /// <summary>
    /// Modify the formula using the passed <paramref name="factory"/>.
    /// </summary>
    /// <param name="formulaA1">Original formula in A1 style.</param>
    /// <param name="row">Row number of formula.</param>
    /// <param name="col">Column number of formula.</param>
    /// <param name="factory">Visitor to transform the formula.</param>
    [Obsolete("Use overload with sheet parameter.")]
    public static string ModifyA1(string formulaA1, int row, int col, IAstFactory<TransformedSymbol, TransformedSymbol, ModContext> factory)
    {
        return ModifyA1(formulaA1, string.Empty, row, col, factory);
    }

    /// <summary>
    /// Modify the formula using the passed <paramref name="factory"/>.
    /// </summary>
    /// <param name="formulaA1">Original formula in A1 style.</param>
    /// <param name="sheet">Name of the sheet where is the formula.</param>
    /// <param name="row">Row number of formula.</param>
    /// <param name="col">Column number of formula.</param>
    /// <param name="factory">Visitor to transform the formula.</param>
    public static string ModifyA1(string formulaA1, string sheet, int row, int col, IAstFactory<TransformedSymbol, TransformedSymbol, ModContext> factory)
    {
        var ctx = new ModContext(formulaA1, sheet, row, col, isA1: true);
        var transformedFormula = FormulaParser<TransformedSymbol, TransformedSymbol, ModContext>.CellFormulaA1(formulaA1, ctx, factory);
        return Normalize(transformedFormula, formulaA1);
    }

    private static string Normalize(TransformedSymbol transformedFormula, string originalFormula)
    {
        // Because of intersection operator, we trim the whitespaces at the end before sending
        // formula to the parser. Add them back, if necessary.
        var trimmedLength = originalFormula.AsSpan().TrimEnd().Length;
        var trimmedEnd = originalFormula.AsSpan(trimmedLength);

        // The whitespaces at the start of the formula are not a part of most nodes.
        var trimmedStart = originalFormula.AsSpan(0, Math.Min(transformedFormula.OriginalRange.Start, trimmedLength));
        if (trimmedStart.IsEmpty || !trimmedStart.IsWhiteSpace())
            return transformedFormula.ToString(trimmedEnd);

        return string.Concat(trimmedStart, transformedFormula.AsSpan(), trimmedEnd);
    }

    private class TextVisitorR1C1 : RefModVisitor
    {
        internal override ReferenceArea? ModifyRef(ModContext ctx, ReferenceArea reference)
        {
            return reference.ToR1C1(ctx.Row, ctx.Col);
        }

        internal override RowCol? ModifyCellFunction(ModContext ctx, RowCol cell)
        {
            return cell.ToR1C1(ctx.Row, ctx.Col);
        }

        internal override string? ModifyName(ModContext ctx, ReadOnlySpan<char> name)
        {
            return IsReference(name) ? AddPrefix(name) : null;
        }

        protected override ReadOnlySpan<char> ModifyFunction(ModContext ctx, ReadOnlySpan<char> functionName)
        {
            // A call of a parameter needs the same name as the parameter. A function of a user can also have the name `c`.
            return IsReference(functionName) && HasName(ctx, functionName) ? AddPrefix(functionName) : functionName;
        }

        private static bool IsReference(ReadOnlySpan<char> name)
        {
            // Only these letters can start an R1C1 reference. Most names do not need the lexer.
            return name[0] is 'R' or 'r' or 'C' or 'c' && !RolexLexer.IsNameR1C1(name);
        }

        private static string AddPrefix(ReadOnlySpan<char> name)
        {
            return string.Concat(PARAMETER_PREFIX, name);
        }

        private static bool HasName(ModContext ctx, ReadOnlySpan<char> name)
        {
            // The visitor gets the call before the function that has the parameter, so it reads the names of the complete formula.
            ctx.ReferenceNames ??= GetReferenceNames(ctx.Formula);
            return ctx.ReferenceNames.GetAlternateLookup<ReadOnlySpan<char>>().Contains(name);
        }

        private static HashSet<string> GetReferenceNames(ReadOnlySpan<char> formula)
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var token in RolexLexer.GetTokensA1(formula))
            {
                if (token.SymbolId != Token.NAME)
                    continue;

                var name = formula.Slice(token.StartIndex, token.Length);
                if (IsReference(name))
                    names.Add(name.ToString());
            }

            return names;
        }
    }

    private class TextVisitorA1 : RefModVisitor
    {
        internal override ReferenceArea? ModifyRef(ModContext ctx, ReferenceArea reference)
        {
            return reference.ToA1OrError(ctx.Row, ctx.Col);
        }

        internal override RowCol? ModifyCellFunction(ModContext ctx, RowCol cell)
        {
            return cell.ToA1OrError(ctx.Row, ctx.Col);
        }
    }
}