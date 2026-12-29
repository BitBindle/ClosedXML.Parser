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
    private const string OPTIONAL_PARAMETER_PREFIX = "_xlop.";
    private static readonly TextVisitorR1C1 s_visitorR1C1 = new();
    private static readonly TextVisitorA1 s_visitorA1 = new();

    /// <summary>
    /// Convert a formula in <em>A1</em> form to the <em>R1C1</em> form.
    /// </summary>
    /// <remarks>
    /// A name such as <c>c</c> or <c>r</c> is a reference in the <em>R1C1</em> form. Excel accepts it only for a parameter of <c>LET</c>
    /// or <c>LAMBDA</c>. The method adds the prefix <c>_xlpm.</c> that this parameter has in a file, for example <c>_xlpm.c</c>. An
    /// optional parameter such as <c>[c]</c> gets the prefix <c>_xlop.</c> in its declaration.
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
    /// <remarks>
    /// A name such as <c>x1</c> is a reference in the <em>A1</em> form. In the <em>R1C1</em> form, Excel accepts it only for a parameter of
    /// <c>LET</c> or <c>LAMBDA</c>. The method adds the prefix <c>_xlpm.</c> that this parameter has in a file, for example <c>_xlpm.x1</c>. An
    /// optional parameter such as <c>[x1]</c> gets the prefix <c>_xlop.</c> in its declaration.
    /// </remarks>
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

    private class TextVisitorR1C1 : ConverterVisitor
    {
        internal override ReferenceArea? ModifyRef(ModContext ctx, ReferenceArea reference)
        {
            return reference.ToR1C1(ctx.Row, ctx.Col);
        }

        internal override RowCol? ModifyCellFunction(ModContext ctx, RowCol cell)
        {
            return cell.ToR1C1(ctx.Row, ctx.Col);
        }

        protected override bool IsReference(ReadOnlySpan<char> name)
        {
            // Only these letters can start an R1C1 reference. Most names do not need the lexer.
            return name[0] is 'R' or 'r' or 'C' or 'c' && !RolexLexer.IsNameR1C1(name);
        }

        protected override List<Token> GetTokens(ReadOnlySpan<char> formula)
        {
            return RolexLexer.GetTokensA1(formula);
        }

        protected override bool IsOriginalName(ReadOnlySpan<char> name)
        {
            return RolexLexer.IsNameA1(name);
        }
    }

    private class TextVisitorA1 : ConverterVisitor
    {
        internal override ReferenceArea? ModifyRef(ModContext ctx, ReferenceArea reference)
        {
            return reference.ToA1OrError(ctx.Row, ctx.Col);
        }

        internal override RowCol? ModifyCellFunction(ModContext ctx, RowCol cell)
        {
            return cell.ToA1OrError(ctx.Row, ctx.Col);
        }

        protected override bool IsReference(ReadOnlySpan<char> name)
        {
            // A cell reference ends with the number of its row. Most names do not need the lexer.
            return char.IsAsciiDigit(name[^1]) && !RolexLexer.IsNameA1(name);
        }

        protected override List<Token> GetTokens(ReadOnlySpan<char> formula)
        {
            return RolexLexer.GetTokensR1C1(formula);
        }

        protected override bool IsOriginalName(ReadOnlySpan<char> name)
        {
            return RolexLexer.IsNameR1C1(name);
        }
    }

    /// <summary>
    /// A visitor that changes the style of the references. It adds a prefix to a parameter with a name that is a reference in the new style.
    /// </summary>
    private abstract class ConverterVisitor : RefModVisitor
    {
        /// <summary>
        /// Is the name of the original formula a reference in the new style?
        /// </summary>
        protected abstract bool IsReference(ReadOnlySpan<char> name);

        /// <summary>
        /// Get the tokens of the original formula.
        /// </summary>
        protected abstract List<Token> GetTokens(ReadOnlySpan<char> formula);

        /// <summary>
        /// Is the text a name in the style of the original formula?
        /// </summary>
        protected abstract bool IsOriginalName(ReadOnlySpan<char> name);

        internal override string? ModifyName(ModContext ctx, ReadOnlySpan<char> name)
        {
            return IsReference(name) ? AddPrefix(name) : null;
        }

        protected override ReadOnlySpan<char> ModifyFunction(ModContext ctx, ReadOnlySpan<char> functionName)
        {
            // A call of a parameter needs the same name as the parameter. A function of a user can also have a name such as `c`.
            // In a call, the lexer reads LOG10 as the function. The other functions of Excel do not have the text of a reference.
            var isParameter = IsReference(functionName) && !functionName.Equals("LOG10", StringComparison.OrdinalIgnoreCase) && HasName(ctx, functionName);
            return isParameter ? AddPrefix(functionName) : functionName;
        }

        internal override IReadOnlyList<TransformedSymbol> ModifyArguments(ModContext ctx, ReadOnlySpan<char> functionName, IReadOnlyList<TransformedSymbol> arguments)
        {
            if (!TokenParser.IsLambda(functionName))
                return arguments;

            // The parser reads an optional parameter as a column of a table. The last argument is the result and not a parameter.
            TransformedSymbol[]? modified = null;
            for (var i = 0; i < arguments.Count - 1; ++i)
            {
                var range = arguments[i].OriginalRange;
                var parameter = GetOptionalParameter(ctx.Formula.AsSpan(range.Start, range.End - range.Start));
                if (parameter.IsEmpty || !IsReference(parameter))
                    continue;

                modified ??= [.. arguments];
                modified[i] = TransformedSymbol.ToText(ctx.Formula, range, string.Concat(OPTIONAL_PARAMETER_PREFIX, parameter));
            }

            return modified ?? arguments;
        }

        /// <summary>
        /// Get the name of an optional parameter of <c>LAMBDA</c>, for example <c>c</c> for <c>[c]</c>. The name of other text is empty.
        /// </summary>
        private ReadOnlySpan<char> GetOptionalParameter(ReadOnlySpan<char> text)
        {
            if (text.Trim() is not ['[', .. var name, ']'])
                return default;

            name = name.Trim();
            return IsOriginalName(name) ? name : default;
        }

        private static string AddPrefix(ReadOnlySpan<char> name)
        {
            return string.Concat(PARAMETER_PREFIX, name);
        }

        private bool HasName(ModContext ctx, ReadOnlySpan<char> name)
        {
            // The visitor gets the call before the function that has the parameter, so it reads the names of the complete formula.
            ctx.ReferenceNames ??= GetReferenceNames(ctx.Formula);
            return ctx.ReferenceNames.GetAlternateLookup<ReadOnlySpan<char>>().Contains(name);
        }

        private HashSet<string> GetReferenceNames(ReadOnlySpan<char> formula)
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var tokens = GetTokens(formula);

            // Is the open brace a call of LAMBDA?
            var braces = new Stack<bool>();
            for (var i = 0; i < tokens.Count; ++i)
            {
                var token = tokens[i];
                var text = formula.Slice(token.StartIndex, token.Length);
                switch (token.SymbolId)
                {
                    case Token.USER_DEFINED_FUNCTION_NAME:
                        // A function of a sheet or of a workbook is not LAMBDA.
                        var hasPrefix = i > 0 && tokens[i - 1].SymbolId is Token.SINGLE_SHEET_PREFIX or Token.BOOK_PREFIX;
                        braces.Push(!hasPrefix && TokenParser.IsLambda(TokenParser.ExtractLocalFunctionName(text)));
                        break;
                    case Token.OPEN_BRACE:
                    case Token.REF_FUNCTION_LIST:
                    case Token.CELL_FUNCTION_LIST:
                        braces.Push(false);
                        break;
                    case Token.CLOSE_BRACE:
                        braces.TryPop(out _);
                        break;
                    case Token.NAME when IsReference(text):
                        names.Add(text.ToString());
                        break;
                    case Token.INTRA_TABLE_REFERENCE when braces.TryPeek(out var isLambda) && isLambda && IsParameter(tokens, i):
                        var parameter = GetOptionalParameter(text);
                        if (!parameter.IsEmpty && IsReference(parameter))
                            names.Add(parameter.ToString());

                        break;
                }
            }

            return names;
        }

        /// <summary>
        /// Is the token a complete argument, but not the last one? The last argument of <c>LAMBDA</c> is the result.
        /// </summary>
        private static bool IsParameter(List<Token> tokens, int index)
        {
            // The first token of a formula is not in a function, and the last token is an end or an error.
            return tokens[index - 1].SymbolId is Token.USER_DEFINED_FUNCTION_NAME or Token.COMMA && tokens[index + 1].SymbolId == Token.COMMA;
        }
    }
}
