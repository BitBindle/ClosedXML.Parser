using System;
using System.Collections.Generic;
using System.Text;

namespace ClosedXML.Parser;

/// <summary>
/// It's designed to allow modifications of references, e.g. renaming, moving references
/// and so on. Just inherit it and override one of <c>virtual Modify*</c> methods.
/// </summary>
public class RefModVisitor : IAstFactory<TransformedSymbol, TransformedSymbol, ModContext>
{
    private const string REF_ERROR = "#REF!";
    private const string BANG_REF_ERROR = "!#REF!";
    private static readonly CopyVisitor s_copyVisitor = new();

    /// <inheritdoc />
    public TransformedSymbol LogicalValue(ModContext ctx, SymbolRange range, bool value)
    {
        return s_copyVisitor.LogicalValue(ctx, range, value);
    }

    /// <inheritdoc />
    public TransformedSymbol NumberValue(ModContext ctx, SymbolRange range, double value)
    {
        return s_copyVisitor.NumberValue(ctx, range, value);
    }

    /// <inheritdoc />
    public TransformedSymbol TextValue(ModContext ctx, SymbolRange range, ReadOnlySpan<char> text)
    {
        return s_copyVisitor.TextValue(ctx, range, text);
    }

    /// <inheritdoc />
    public TransformedSymbol ErrorValue(ModContext ctx, SymbolRange range, ReadOnlySpan<char> error)
    {
        return s_copyVisitor.ErrorValue(ctx, range, error);
    }

    /// <inheritdoc />
    public TransformedSymbol ArrayNode(ModContext ctx, SymbolRange range, int rows, int columns, IReadOnlyList<TransformedSymbol> elements)
    {
        return s_copyVisitor.ArrayNode(ctx, range, rows, columns, elements);
    }

    /// <inheritdoc />
    public TransformedSymbol BlankNode(ModContext ctx, SymbolRange range)
    {
        return s_copyVisitor.BlankNode(ctx, range);
    }

    /// <inheritdoc />
    public TransformedSymbol LogicalNode(ModContext ctx, SymbolRange range, bool value)
    {
        return s_copyVisitor.LogicalNode(ctx, range, value);
    }

    /// <inheritdoc />
    public TransformedSymbol ErrorNode(ModContext ctx, SymbolRange range, ReadOnlySpan<char> error)
    {
        if (range.Length == error.Length)
            return TransformedSymbol.CopyOriginal(ctx.Formula, range);

        // Deal with `Sheet!REF!`, `#REF!A1` and `#REF!#REF!`
        var symbol = ctx.Formula.AsSpan().Slice(range.Start, range.Length);
        var sheetIsRefError = symbol.StartsWith(REF_ERROR.AsSpan(), StringComparison.OrdinalIgnoreCase);

        if (sheetIsRefError)
        {
            // #REF!A1 is invalid formula that can't be parsed by Excel. It is displayed, but
            // likely only because it is a serialization of internal structures. When sheet is
            // deleted, the result is #REF!, which is how it is actually saved in the file.
            return TransformedSymbol.ToText(ctx.Formula, range, REF_ERROR);
        }

        // `!#REF!` has no sheet name.
        if (symbol[0] == '!')
            return TransformedSymbol.CopyOriginal(ctx.Formula, range);

        // Sheet!#REF! is a valid formula per grammar and Excel, though it displeases me.
        // The sheet prefix can be in quotes and can have a workbook index, so parse it.
        var sheetPrefix = symbol.Slice(0, symbol.Length - REF_ERROR.Length);
        TokenParser.ParseSingleSheetPrefix(sheetPrefix, out var workbookIndex, out var sheet);
        if (workbookIndex is not null)
        {
            // A sheet of another workbook does not change, the same as in ExternalSheetReference,
            // ExternalFunction and ExternalSheetName.
            return TransformedSymbol.CopyOriginal(ctx.Formula, range);
        }

        var modifiedSheet = ModifySheet(ctx, sheet);
        var nodeText = new StringBuilder()
            .AppendSheetReference(modifiedSheet)
            .Append(symbol.Slice(symbol.Length - REF_ERROR.Length))
            .ToString();
        return TransformedSymbol.ToText(ctx.Formula, range, nodeText);
    }

    /// <inheritdoc />
    public TransformedSymbol NumberNode(ModContext ctx, SymbolRange range, double value)
    {
        return s_copyVisitor.NumberNode(ctx, range, value);
    }

    /// <inheritdoc />
    public TransformedSymbol TextNode(ModContext ctx, SymbolRange range, ReadOnlySpan<char> text)
    {
        return s_copyVisitor.TextNode(ctx, range, text);
    }

    /// <inheritdoc />
    public TransformedSymbol Reference(ModContext ctx, SymbolRange range, ReferenceArea reference)
    {
        var modifiedReference = ModifyRef(ctx, reference);
        if (modifiedReference is null)
            return TransformedSymbol.ToText(ctx.Formula, range, REF_ERROR);

        return s_copyVisitor.Reference(ctx, range, modifiedReference.Value);
    }

    /// <inheritdoc />
    public TransformedSymbol SheetReference(ModContext ctx, SymbolRange range, ReadOnlySpan<char> sheet, ReferenceArea reference)
    {
        var modifiedSheet = ModifySheet(ctx, sheet);
        var modifiedReference = ModifyRef(ctx, reference);
        if (modifiedSheet.IsEmpty || modifiedReference is null)
            return TransformedSymbol.ToText(ctx.Formula, range, REF_ERROR);

        return s_copyVisitor.SheetReference(ctx, range, modifiedSheet, modifiedReference.Value);
    }

    /// <inheritdoc />
    public TransformedSymbol BangReference(ModContext ctx, SymbolRange range, ReferenceArea reference)
    {
        var modifiedReference = ModifyRef(ctx, reference);
        if (modifiedReference is null)
            return TransformedSymbol.ToText(ctx.Formula, range, BANG_REF_ERROR);

        return s_copyVisitor.BangReference(ctx, range, modifiedReference.Value);
    }

    /// <inheritdoc />
    public TransformedSymbol Reference3D(ModContext ctx, SymbolRange range, ReadOnlySpan<char> firstSheet, ReadOnlySpan<char> lastSheet, ReferenceArea reference)
    {
        var modifiedFirstSheet = ModifySheet(ctx, firstSheet);
        var modifiedLastSheet = ModifySheet(ctx, lastSheet);
        var modifiedReference = ModifyRef(ctx, reference);
        if (modifiedFirstSheet.IsEmpty || modifiedLastSheet.IsEmpty || modifiedReference is null)
            return TransformedSymbol.ToText(ctx.Formula, range, REF_ERROR);

        return s_copyVisitor.Reference3D(ctx, range, modifiedFirstSheet, modifiedLastSheet, modifiedReference.Value);
    }

    /// <inheritdoc />
    public TransformedSymbol ExternalSheetReference(ModContext ctx, SymbolRange range, int workbookIndex, ReadOnlySpan<char> sheet, ReferenceArea reference)
    {
        var modifiedReference = ModifyRef(ctx, reference);
        if (modifiedReference is null)
            return TransformedSymbol.ToText(ctx.Formula, range, REF_ERROR);

        return s_copyVisitor.ExternalSheetReference(ctx, range, workbookIndex, sheet, modifiedReference.Value);
    }

    /// <inheritdoc />
    public TransformedSymbol ExternalReference3D(ModContext ctx, SymbolRange range, int workbookIndex, ReadOnlySpan<char> firstSheet, ReadOnlySpan<char> lastSheet, ReferenceArea reference)
    {
        // The sheets are in another workbook, so they do not change, the same as in
        // ExternalSheetReference.
        var modifiedReference = ModifyRef(ctx, reference);
        if (modifiedReference is null)
            return TransformedSymbol.ToText(ctx.Formula, range, REF_ERROR);

        return s_copyVisitor.ExternalReference3D(ctx, range, workbookIndex, firstSheet, lastSheet, modifiedReference.Value);
    }

    /// <inheritdoc />
    public TransformedSymbol Function(ModContext ctx, SymbolRange range, ReadOnlySpan<char> functionName, IReadOnlyList<TransformedSymbol> arguments)
    {
        var modifiedFunction = ModifyFunction(ctx, range, functionName);
        return s_copyVisitor.Function(ctx, range, modifiedFunction, ModifyArguments(ctx, functionName, arguments));
    }

    /// <inheritdoc />
    public TransformedSymbol Function(ModContext ctx, SymbolRange range, ReadOnlySpan<char> sheetName, ReadOnlySpan<char> functionName, IReadOnlyList<TransformedSymbol> arguments)
    {
        var modifiedSheet = ModifySheet(ctx, sheetName);
        if (modifiedSheet.IsEmpty)
            return TransformedSymbol.ToText(ctx.Formula, range, REF_ERROR);

        return s_copyVisitor.Function(ctx, range, modifiedSheet, functionName, arguments);
    }

    /// <inheritdoc />
    public TransformedSymbol ExternalFunction(ModContext ctx, SymbolRange range, int workbookIndex, ReadOnlySpan<char> sheetName, ReadOnlySpan<char> functionName, IReadOnlyList<TransformedSymbol> arguments)
    {
        return s_copyVisitor.ExternalFunction(ctx, range, workbookIndex, sheetName, functionName, arguments);
    }

    /// <inheritdoc />
    public TransformedSymbol ExternalFunction(ModContext ctx, SymbolRange range, int workbookIndex, ReadOnlySpan<char> functionName, IReadOnlyList<TransformedSymbol> arguments)
    {
        return s_copyVisitor.ExternalFunction(ctx, range, workbookIndex, functionName, arguments);
    }

    /// <inheritdoc />
    public TransformedSymbol CellFunction(ModContext ctx, SymbolRange range, RowCol cell, IReadOnlyList<TransformedSymbol> arguments)
    {
        // Parser doesn't detect LOG10 as a function (there is no list of functions),
        // but as a cell function. Make sure not to transform it.
        var functionName = ctx.Formula.AsSpan(range.Start, ctx.Formula.IndexOf('(', range.Start) - range.Start);
        if (functionName.Equals("LOG10".AsSpan(), StringComparison.OrdinalIgnoreCase))
        {
            var modifiedName = ModifyFunction(ctx, functionName);
            return s_copyVisitor.Function(ctx, range, modifiedName, arguments);
        }

        var modifiedCell = ModifyCellFunction(ctx, cell);
        if (modifiedCell is null)
            return TransformedSymbol.ToText(ctx.Formula, range, REF_ERROR);

        return s_copyVisitor.CellFunction(ctx, range, modifiedCell.Value, arguments);
    }

    /// <inheritdoc />
    public TransformedSymbol LambdaCall(ModContext ctx, SymbolRange range, TransformedSymbol function, IReadOnlyList<TransformedSymbol> arguments)
    {
        // The function of a deleted sheet or cell is an error, and `#REF!(1)` is not a valid formula.
        if (function.AsSpan().SequenceEqual(REF_ERROR))
            return TransformedSymbol.ToText(ctx.Formula, range, REF_ERROR);

        return s_copyVisitor.LambdaCall(ctx, range, function, arguments);
    }

    /// <inheritdoc />
    public TransformedSymbol StructureReference(ModContext ctx, SymbolRange range, StructuredReferenceArea area, ReadOnlySpan<char> firstColumn, ReadOnlySpan<char> lastColumn)
    {
        return s_copyVisitor.StructureReference(ctx, range, area, firstColumn, lastColumn);
    }

    /// <inheritdoc />
    public TransformedSymbol StructureReference(ModContext ctx, SymbolRange range, ReadOnlySpan<char> table, StructuredReferenceArea area, ReadOnlySpan<char> firstColumn, ReadOnlySpan<char> lastColumn)
    {
        var modifiedTableName = ModifyTable(ctx, table);
        if (modifiedTableName.IsEmpty)
            return TransformedSymbol.ToText(ctx.Formula, range, REF_ERROR);

        return s_copyVisitor.StructureReference(ctx, range, modifiedTableName, area, firstColumn, lastColumn);
    }

    /// <inheritdoc />
    public TransformedSymbol ExternalStructureReference(ModContext ctx, SymbolRange range, int workbookIndex, ReadOnlySpan<char> table, StructuredReferenceArea area, ReadOnlySpan<char> firstColumn, ReadOnlySpan<char> lastColumn)
    {
        return s_copyVisitor.ExternalStructureReference(ctx, range, workbookIndex, table, area, firstColumn, lastColumn);
    }

    /// <inheritdoc />
    public TransformedSymbol Name(ModContext ctx, SymbolRange range, ReadOnlySpan<char> name)
    {
        var modifiedName = ModifyName(ctx, name);
        if (modifiedName is not null)
            return TransformedSymbol.ToText(ctx.Formula, range, modifiedName);

        return s_copyVisitor.Name(ctx, range, name);
    }

    /// <inheritdoc />
    public TransformedSymbol SheetName(ModContext ctx, SymbolRange range, ReadOnlySpan<char> sheet, ReadOnlySpan<char> name)
    {
        var modifiedSheet = ModifySheet(ctx, sheet);
        if (modifiedSheet.IsEmpty)
            return TransformedSymbol.ToText(ctx.Formula, range, REF_ERROR);

        return s_copyVisitor.SheetName(ctx, range, modifiedSheet, name);
    }

    /// <inheritdoc />
    public TransformedSymbol BangName(ModContext ctx, SymbolRange range, ReadOnlySpan<char> name)
    {
        return s_copyVisitor.BangName(ctx, range, name);
    }

    /// <inheritdoc />
    public TransformedSymbol ExternalName(ModContext ctx, SymbolRange range, int workbookIndex, ReadOnlySpan<char> name)
    {
        return s_copyVisitor.ExternalName(ctx, range, workbookIndex, name);
    }

    /// <inheritdoc />
    public TransformedSymbol ExternalSheetName(ModContext ctx, SymbolRange range, int workbookIndex, ReadOnlySpan<char> sheet, ReadOnlySpan<char> name)
    {
        return s_copyVisitor.ExternalSheetName(ctx, range, workbookIndex, sheet, name);
    }

    /// <inheritdoc />
    public TransformedSymbol BinaryNode(ModContext ctx, SymbolRange range, BinaryOperation operation, TransformedSymbol leftNode, TransformedSymbol rightNode)
    {
        var node = s_copyVisitor.BinaryNode(ctx, range, operation, leftNode, rightNode);
        if (operation != BinaryOperation.Range || !NeedsBraces(node, leftNode))
            return node;

        // A brace directly after a name or a reference is a call, so the space of an intersection stays before the brace.
        var left = leftNode.AsSpan();
        var spaceLength = left.Length - left.TrimStart().Length;
        var leftText = string.Concat(left[..spaceLength], "(", left[spaceLength..], ")");
        var leftWithBraces = TransformedSymbol.ToText(ctx.Formula, leftNode.OriginalRange, leftText);
        return s_copyVisitor.BinaryNode(ctx, range, operation, leftWithBraces, rightNode);
    }

    /// <inheritdoc />
    public TransformedSymbol Unary(ModContext ctx, SymbolRange range, UnaryOperation operation, TransformedSymbol node)
    {
        return s_copyVisitor.Unary(ctx, range, operation, node);
    }

    /// <inheritdoc />
    public TransformedSymbol Nested(ModContext ctx, SymbolRange range, TransformedSymbol node)
    {
        return s_copyVisitor.Nested(ctx, range, node);
    }

    /// <summary>
    /// Modify the name of a sheet, for example to rename it. The visitor calls it only for sheets
    /// of the workbook of the formula. Sheets of other workbooks do not change.
    /// </summary>
    /// <param name="ctx">The transformation context.</param>
    /// <param name="sheetName">Original sheet name, unescaped. The span is valid only during the call.</param>
    /// <returns>New sheet name, unescaped. If empty, it indicates sheet has been deleted and should be replaced with <c>#REF!</c>.</returns>
    protected virtual ReadOnlySpan<char> ModifySheet(ModContext ctx, ReadOnlySpan<char> sheetName)
    {
        return sheetName;
    }

    /// <summary>
    /// Modify the name of a table, for example to rename it.
    /// </summary>
    /// <param name="ctx">The origin of formula.</param>
    /// <param name="table">Original name of a table. The span is valid only during the call.</param>
    /// <returns>Modified name of a table or empty if <c>#REF!</c>.</returns>
    protected virtual ReadOnlySpan<char> ModifyTable(ModContext ctx, ReadOnlySpan<char> table)
    {
        return table;
    }

    /// <summary>
    /// An extension to modify name of a function. Doesn't modify the sheet/external functions.
    /// </summary>
    /// <param name="ctx">The transformation context.</param>
    /// <param name="functionName">Original name of function.</param>
    /// <returns>New name of a function.</returns>
    protected virtual ReadOnlySpan<char> ModifyFunction(ModContext ctx, ReadOnlySpan<char> functionName)
    {
        return functionName;
    }

    /// <inheritdoc cref="ModifyFunction(ModContext, ReadOnlySpan{char})"/>
    /// <param name="ctx">The transformation context.</param>
    /// <param name="range">The range of the call in the formula.</param>
    /// <param name="functionName">Original name of function.</param>
    internal virtual ReadOnlySpan<char> ModifyFunction(ModContext ctx, SymbolRange range, ReadOnlySpan<char> functionName)
    {
        return ModifyFunction(ctx, functionName);
    }

    /// <summary>
    /// Does the first operand of a range need braces, because the text of the range has a different meaning without them?
    /// </summary>
    internal virtual bool NeedsBraces(TransformedSymbol rangeNode, TransformedSymbol leftNode)
    {
        return false;
    }

    /// <summary>
    /// Modify the arguments of a function, for example the optional parameters of <c>LAMBDA</c>.
    /// </summary>
    /// <param name="ctx">The transformation context.</param>
    /// <param name="functionName">Original name of function.</param>
    /// <param name="arguments">The arguments. The visitor has already modified each one.</param>
    /// <returns>The new arguments, or <paramref name="arguments"/> if they do not change.</returns>
    internal virtual IReadOnlyList<TransformedSymbol> ModifyArguments(ModContext ctx, ReadOnlySpan<char> functionName, IReadOnlyList<TransformedSymbol> arguments)
    {
        return arguments;
    }

    /// <summary>
    /// Modify a name without a sheet or a workbook, for example a parameter of <c>LET</c>.
    /// </summary>
    /// <param name="ctx">The transformation context.</param>
    /// <param name="name">Original name. The span is valid only during the call.</param>
    /// <returns>The text of the new name, or null if the name does not change.</returns>
    internal virtual string? ModifyName(ModContext ctx, ReadOnlySpan<char> name)
    {
        return null;
    }

    /// <summary>
    /// Modify reference to a cell. This method is called for every place where is a ref and is
    /// mostly intended to change reference style.
    /// </summary>
    /// <param name="ctx">The origin of formula.</param>
    /// <param name="reference">Area reference.</param>
    /// <returns>Modified reference or null if <c>#REF!</c>.</returns>
    internal virtual ReferenceArea? ModifyRef(ModContext ctx, ReferenceArea reference)
    {
        return reference;
    }

    /// <summary>
    /// Modify reference to a cell function.
    /// </summary>
    /// <param name="ctx">The transformation context.</param>
    /// <param name="cell">Original cell containing function.</param>
    /// <returns>Modified reference or null if <c>#REF!</c>.</returns>
    internal virtual RowCol? ModifyCellFunction(ModContext ctx, RowCol cell)
    {
        return cell;
    }
}
