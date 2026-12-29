using System;
using System.Diagnostics;
using static ClosedXML.Parser.ReferenceAxisType;

namespace ClosedXML.Parser;

internal static class TokenParser
{
    /// <summary>
    /// Parse <see cref="Token.SINGLE_SHEET_PREFIX"/> token.
    /// </summary>
    internal static void ParseSingleSheetPrefix(ReadOnlySpan<char> input, out int? index, out ReadOnlySpan<char> sheetName)
    {
        // There can be whitespaces after exclamation mark at the end of a token.
        input = input.TrimEnd();
        var isEscaped = input[0] == '\'';
        input = isEscaped
            ? input.Slice(1, input.Length - 3) // second sheet name ends with TICK EXCLAMATION_MARK ('!). 
            : input.Slice(0, input.Length - 1); // only strip exclamation mark

        // Parse optional WORKBOOK_INDEX
        input = ExtractWorkbookIndex(input, out index);

        var sheetRangeSpan = input;
        if (!isEscaped)
        {
            // SHEET_NAME
            sheetName = sheetRangeSpan;
            return;
        }

        // The ending '! have been stripped from escape
        sheetName = GetEscapedSheetName(input);
    }

    /// <summary>
    /// Parse token <see cref="Token.SHEET_RANGE_PREFIX"/>
    /// </summary>
    internal static void ParseSheetRangePrefix(ReadOnlySpan<char> input, out int? index, out ReadOnlySpan<char> firstSheetName, out ReadOnlySpan<char> secondSheetName)
    {
        var isEscaped = input[0] == '\'';
        input = isEscaped
            ? input.Slice(1, input.Length - 3) // second sheet name ends with TICK EXCLAMATION_MARK ('!). 
            : input.Slice(0, input.Length - 1); // only strip exclamation mark

        // Parse optional WORKBOOK_INDEX
        input = ExtractWorkbookIndex(input, out index);

        var sheetRangeSpan = input;
        if (!isEscaped)
        {
            // SHEET_NAME ':' SHEET_NAME
            var endIndex = sheetRangeSpan.IndexOf(':');
            firstSheetName = sheetRangeSpan.Slice(0, endIndex);
            secondSheetName = sheetRangeSpan.Slice(endIndex + 1);
            return;
        }

        // Parse SHEET_NAME_SPECIAL which can contain escaped tick (') as double tick
        firstSheetName = GetEscapedSheetName(ref input, ':'); // Even escaped sheet name can't contain :
        secondSheetName = GetEscapedSheetName(input);
    }

    private static ReadOnlySpan<char> ExtractWorkbookIndex(ReadOnlySpan<char> input, out int? wbIndex)
    {
        if (input[0] != '[')
        {
            wbIndex = null;
            return input;
        }

        var i = 0;
        var number = 0;
        var c = input[++i];
        do
        {
            number = number * 10 + c - '0';
            c = input[++i];
        } while (c != ']');

        wbIndex = number;
        return input.Slice(i + 1);
    }

    private static ReadOnlySpan<char> GetEscapedSheetName(scoped ref ReadOnlySpan<char> input, char endChar)
    {
        var inputIdx = 0;
        var tickCount = 0;
        do
        {
            if (input[inputIdx] == '\'')
            {
                inputIdx++;
                tickCount++;
            }

            inputIdx++;
        } while (input[inputIdx] != endChar);

        var sheetName = Unescape(input.Slice(0, inputIdx), tickCount);
        input = input.Slice(inputIdx + 1);
        return sheetName;
    }

    private static ReadOnlySpan<char> GetEscapedSheetName(ReadOnlySpan<char> input)
    {
        var inputIdx = 0;
        var tickCount = 0;
        do
        {
            if (input[inputIdx] == '\'')
            {
                inputIdx++;
                tickCount++;
            }

            inputIdx++;
        } while (input.Length > inputIdx);

        return Unescape(input, tickCount);
    }

    /// <summary>
    /// Remove the escape ticks from a name. A tick escapes the char after it.
    /// </summary>
    /// <remarks>
    /// Most names have no escaped char, and their value is a slice of the input with no
    /// allocation. A name with an escaped char gets a new string. A name has no length limit,
    /// so the method uses no buffer on the stack.
    /// </remarks>
    /// <param name="escaped">The escaped name.</param>
    /// <param name="tickCount">The number of escape ticks in the <paramref name="escaped"/> name.</param>
    private static ReadOnlySpan<char> Unescape(ReadOnlySpan<char> escaped, int tickCount)
    {
        if (tickCount == 0)
            return escaped;

        return string.Create(escaped.Length - tickCount, escaped, static (unescaped, escaped) =>
        {
            var unescapedIdx = 0;
            for (var i = 0; i < escaped.Length; i++)
            {
                if (escaped[i] == '\'')
                    i++;

                unescaped[unescapedIdx++] = escaped[i];
            }
        });
    }

    /// <summary>
    /// Get the cell of a <see cref="Token.CELL_FUNCTION_LIST"/> token.
    /// </summary>
    internal static RowCol ExtractCellFunction(ReadOnlySpan<char> cellFunctionToken, bool isA1)
    {
        var i = 0;
        return isA1 ? ReadA1Cell(cellFunctionToken, ref i) : ParseR1C1Reference(cellFunctionToken, ref i);
    }

    internal static ReadOnlySpan<char> ExtractLocalFunctionName(ReadOnlySpan<char> functionNameWithBrace)
    {
        // In most cases, there won't be any whitespace
        var endPosition = functionNameWithBrace[functionNameWithBrace.Length - 1] == '('
            ? functionNameWithBrace.Length - 1
            : functionNameWithBrace.LastIndexOf('(');
        var functionName = functionNameWithBrace.Slice(0, endPosition);
        return functionName;
    }

    /// <summary>
    /// Is the token a call of a future function that can give a reference? The result can then be an operand of
    /// a reference operator. The name can be without the prefix, because a user does not see the prefix.
    /// </summary>
    /// <param name="functionNameWithBrace">A <see cref="Token.USER_DEFINED_FUNCTION_NAME"/> token.</param>
    internal static bool IsFutureRefFunction(ReadOnlySpan<char> functionNameWithBrace)
    {
        var name = RemoveFuturePrefix(ExtractLocalFunctionName(functionNameWithBrace));
        return name.Length switch
        {
            3 => IsName(name, "IFS") || IsName(name, "LET"),
            4 => IsName(name, "DROP") || IsName(name, "TAKE"),
            6 => IsName(name, "LAMBDA") || IsName(name, "SINGLE") || IsName(name, "SWITCH"),
            7 => IsName(name, "XLOOKUP"),
            // Excel shows the _TRO functions as the operators of a trimmed range, for example `A1.:.B9`.
            8 => IsName(name, "_TRO_ALL"),
            9 => IsName(name, "TRIMRANGE"),
            11 => IsName(name, "ANCHORARRAY"),
            12 => IsName(name, "_TRO_LEADING"),
            13 => IsName(name, "_TRO_TRAILING"),
            _ => false
        };
    }

    /// <summary>
    /// Does Excel refuse a call directly after the function? Examples are <c>IFNA(A1,1)(5)</c> and
    /// <c>IFERROR(A1,1)(5)</c>.
    /// </summary>
    /// <param name="functionName">Name of the function, without the brace.</param>
    internal static bool IsFunctionWithoutLambdaResult(ReadOnlySpan<char> functionName)
    {
        var name = RemoveFuturePrefix(functionName);
        return IsName(name, "IFERROR") || IsName(name, "IFNA");
    }

    /// <summary>
    /// Is the function <c>LAMBDA</c>? The name can be without the prefix, because a user does not see the prefix.
    /// </summary>
    /// <param name="functionName">Name of the function, without the brace.</param>
    internal static bool IsLambda(ReadOnlySpan<char> functionName) => IsName(RemoveFuturePrefix(functionName), "LAMBDA");

    /// <summary>
    /// Is the function <c>LET</c>? The name can be without the prefix, because a user does not see the prefix.
    /// </summary>
    /// <param name="functionName">Name of the function, without the brace.</param>
    internal static bool IsLet(ReadOnlySpan<char> functionName) => IsName(RemoveFuturePrefix(functionName), "LET");

    private static ReadOnlySpan<char> RemoveFuturePrefix(ReadOnlySpan<char> functionName)
    {
        const string futurePrefix = "_xlfn.";
        return functionName.StartsWith(futurePrefix, StringComparison.OrdinalIgnoreCase)
            ? functionName.Slice(futurePrefix.Length)
            : functionName;
    }

    private static bool IsName(ReadOnlySpan<char> functionName, string name)
    {
        return functionName.Equals(name, StringComparison.OrdinalIgnoreCase);
    }

    internal static ReferenceArea ParseReference(ReadOnlySpan<char> input, bool isA1)
    {
        return isA1 ? ParseA1Reference(input) : ParseR1C1Reference(input);
    }

    /// <summary>
    /// Parse <c>A1_REFERENCE</c> token in R1C1 mode.
    /// </summary>
    /// <param name="token">The span of a token.</param>
    private static ReferenceArea ParseR1C1Reference(ReadOnlySpan<char> token)
    {
        var i = 0;
        var rowCol1 = ParseR1C1Reference(token, ref i);
        if (i == token.Length)
            return new ReferenceArea(rowCol1, rowCol1);

        if (token[i++] != ':')
            throw Bug();

        var rowCol2 = ParseR1C1Reference(token, ref i);
        return new ReferenceArea(rowCol1, rowCol2);
    }

    private static RowCol ParseR1C1Reference(ReadOnlySpan<char> token, ref int i)
    {
        if (token[i] is 'C' or 'c')
        {
            // Token is COLUMN. ROW must be after column, so there can't be one.
            var loneCol = ReadR1C1Axis(token, ref i);
            return new RowCol(None, 0, loneCol.Type, loneCol.Value, R1C1);
        }

        // It must be a row.
        if (token[i] is not ('R' or 'r'))
            throw Bug();

        var row = ReadR1C1Axis(token, ref i);

        // Token is ROW. Either it has ended or it is followed by :
        if (i == token.Length || token[i] is not ('C' or 'c'))
            return new RowCol(row.Type, row.Value, None, 0, R1C1);

        // Token is ROW COLUMN
        var col = ReadR1C1Axis(token, ref i);
        return new RowCol(row.Type, row.Value, col.Type, col.Value, R1C1);
    }

    /// <summary>
    /// Read the axis value. Can work for row or column.
    /// </summary>
    /// <param name="token">The span of a token.</param>
    /// <param name="currentIdx">Index where is <c>C</c>/<c>R</c>.</param>
    private static (ReferenceAxisType Type, int Value) ReadR1C1Axis(ReadOnlySpan<char> token, ref int currentIdx)
    {
        // There are three possibilities: C only, C[-14] and C123
        var i = currentIdx + 1;
        if (token.Length == i)
        {
            // We are at the end of a formula and the only thing that was left was C/R, an alias for C[0]/R[0]
            currentIdx = i;
            return (Relative, 0);
        }

        if (token[i] == '[')
        {
            // Axis is relative
            ++i;
            var isNegative = token[i] == '-';
            if (isNegative)
                ++i; // Skip sign character

            // Axis is relative and thus must have a position. No need to check
            // length in the loop, because corresponding there must be ]
            var position = 0;
            do
            {
                position = position * 10 + (token[i++] - '0');
            } while (token[i] >= '0' && token[i] <= '9');

            // Index is at the last character that has to be ']'
            currentIdx = ++i;
            return (Relative, isNegative ? -position : position);
        }

        // Axis is absolute or relative [0] without explicit number.
        var absoluteNumber = 0;
        while (i < token.Length && token[i] >= '0' && token[i] <= '9')
            absoluteNumber = absoluteNumber * 10 + (token[i++] - '0');

        currentIdx = i;

        // There is no number after 'C'/'R' => it's a shorthand for `C[0]`/`R[0]`
        if (absoluteNumber == 0)
            return (Relative, 0);

        return (Absolute, absoluteNumber);
    }

    /// <summary>
    /// Extract info about cell reference from a <c>A1_REFERENCE</c> token.
    /// </summary>
    private static ReferenceArea ParseA1Reference(ReadOnlySpan<char> input)
    {
        // The point of this method is to be fast, not pretty. It assumes that input has
        // already been checked by lexer and thus will never be incorrect.
        var i = 0;
        var abs1 = IsAbsolute(input, i);
        if (abs1)
            i++;

        var colStart = IsLetter(input[i]);
        if (!colStart)
        {
            // A1_ROW ':' A1_ROW
            var row1 = ReadRow(input, ref i);
            i++; // Skip ':'
            var absRow2 = IsAbsolute(input, i);
            if (absRow2)
                i++; // Skip '$'

            var row2 = ReadRow(input, ref i);
            return new ReferenceArea(
                new RowCol(abs1 ? Absolute : Relative, row1, None, 0, A1),
                new RowCol(absRow2 ? Absolute : Relative, row2, None, 0, A1));
        }

        var col = ReadColumn(input, ref i);
        if (input[i] == ':')
        {
            // A1_COLUMN ':' A1_COLUMN
            i++; // Skip ':'
            var absCol2 = IsAbsolute(input, i);
            if (absCol2)
                i++;

            var col2 = ReadColumn(input, ref i);
            return new ReferenceArea(
                new RowCol(None, 0, abs1 ? Absolute : Relative, col, A1),
                new RowCol(None, 0, absCol2 ? Absolute : Relative, col2, A1));
        }

        var secondAbsolute = IsAbsolute(input, i);
        if (secondAbsolute)
        {
            // Skip $
            i++;
        }

        // A1_CELL | A1_AREA : A1_CELL ':' A1_CELL
        var row = ReadRow(input, ref i);

        var cell = new RowCol(secondAbsolute, row, abs1, col, A1);
        if (i == input.Length)
        {
            // A1_CELL
            return new ReferenceArea(cell, cell);
        }

        // A1_AREA
        i++; // Skip ':'
        var secondCell = ReadA1Cell(input, ref i);
        return new ReferenceArea(cell, secondCell);
    }

    private static RowCol ReadA1Cell(ReadOnlySpan<char> input, ref int i)
    {
        var colAbs = IsAbsolute(input, i);
        if (colAbs)
            i++;

        var col = ReadColumn(input, ref i);
        var rowAbs = IsAbsolute(input, i);
        if (rowAbs)
            i++;

        var row = ReadRow(input, ref i);
        return new RowCol(rowAbs, row, colAbs, col, A1);
    }

    private static bool IsAbsolute(ReadOnlySpan<char> input, int startIdx) => input[startIdx] == '$';

    // Call only when first char is column
    private static int ReadColumn(ReadOnlySpan<char> input, ref int startIdx)
    {
        var column = 0;
        var i = startIdx;

        do
        {
            var c = input[i];
            var letter = c < 'a' // A is before a 
                ? c - 'A' + 1
                : c - 'a' + 1;
            column = column * 26 + letter;
            i++;
        } while (i < input.Length && IsLetter(input[i]));

        startIdx = i;
        return column;
    }

    private static int ReadRow(ReadOnlySpan<char> input, ref int startIdx)
    {
        var row = 0;
        var i = startIdx;
        do
        {
            var digit = input[i] - '0';
            row = row * 10 + digit;
            i++;
        } while (i < input.Length && input[i] >= '0' && input[i] <= '9');

        startIdx = i;
        return row;
    }

    /// <summary>
    /// Read the area and the columns of a structured reference. In the text <c>[ \n]</c>, the grammar reads
    /// the line break as the name of a column. The method reads only whitespaces, so it refuses the text.
    /// </summary>
    /// <param name="input">The token <c>INTRA_TABLE_REFERENCE</c>. Whitespaces can be around it.</param>
    /// <param name="area">The area of the table.</param>
    /// <param name="firstColumn">The first column, unescaped, or empty for no column.</param>
    /// <param name="lastColumn">The last column, unescaped, or empty if there is no range of columns.</param>
    /// <returns><c>false</c> if the method cannot read the text.</returns>
    internal static bool TryParseIntraTableReference(ReadOnlySpan<char> input, out StructuredReferenceArea area, out ReadOnlySpan<char> firstColumn, out ReadOnlySpan<char> lastColumn)
    {
        area = StructuredReferenceArea.None;
        firstColumn = ReadOnlySpan<char>.Empty;
        lastColumn = ReadOnlySpan<char>.Empty;

        input = SkipWhiteSpaces(input);
        if (input[1] == '#')
        {
            // Pattern is a KEYWORD
            return TryReadKeyword(ref input, ref area);
        }

        // Skip the outer brackets. Only whitespaces can be after the end bracket.
        var end = input.Length - 1;
        while (IsWhiteSpace(input[end]))
            end--;

        var rest = input[1..end];
        if (rest.IsEmpty)
        {
            // Pattern is '[]', i.e. whole table.
            return true;
        }

        // Pattern is SPACED_LBRACKET INNER_REFERENCE SPACED_RBRACKET or '[' SIMPLE_COLUMN_NAME ']'.
        // A simple column name can start with a line break, for example '[\nFirst]'.
        var inner = SkipWhiteSpaces(rest);
        if (rest[0] == ' ' || (!inner.IsEmpty && inner[0] == '['))
            rest = inner;

        while (rest.Length > 1 && rest[0] == '[' && rest[1] == '#')
        {
            if (!TryReadKeyword(ref rest, ref area))
                return false;

            rest = SkipWhiteSpaces(rest);
            if (rest.IsEmpty)
            {
                // Pattern is a keyword list without a column, for example '[[#Data],[#Totals]]'.
                return true;
            }

            if (rest[0] != ',')
                return false;

            rest = SkipWhiteSpaces(rest[1..]);
        }

        // After the keyword list, we get either a COLUMN or a COLUMN:COLUMN
        if (rest.IsEmpty)
            return false;

        if (rest[0] != '[')
            return TryReadSimpleColumns(rest, out firstColumn, out lastColumn);

        if (!TryReadBracketColumn(ref rest, out firstColumn))
            return false;

        rest = SkipWhiteSpaces(rest);
        if (rest.IsEmpty)
            return true;

        if (rest[0] != ':')
            return false;

        rest = rest[1..];
        var bracketColumn = SkipWhiteSpaces(rest);
        if (!bracketColumn.IsEmpty && bracketColumn[0] == '[')
            return TryReadBracketColumn(ref bracketColumn, out lastColumn) && SkipWhiteSpaces(bracketColumn).IsEmpty;

        return TryReadSimpleColumn(rest, out lastColumn);
    }

    private static ReadOnlySpan<char> SkipWhiteSpaces(ReadOnlySpan<char> input)
    {
        var i = 0;
        while (i < input.Length && IsWhiteSpace(input[i]))
            i++;

        return input[i..];
    }

    /// <summary>
    /// Read one or two columns without an inner bracket at the start, for example <c>First</c>,
    /// <c>First:Last</c> or <c>First:[Last]</c>.
    /// </summary>
    /// <remarks>
    /// A colon can also be a character of the name. The first colon that can separate two simple
    /// column names makes a range. A simple column name has no space at the start or the end.
    /// </remarks>
    private static bool TryReadSimpleColumns(ReadOnlySpan<char> input, out ReadOnlySpan<char> firstColumn, out ReadOnlySpan<char> lastColumn)
    {
        firstColumn = ReadOnlySpan<char>.Empty;
        lastColumn = ReadOnlySpan<char>.Empty;
        input = input.TrimEnd(' ');

        var separator = -1;
        var separatorTickCount = 0;
        var tickCount = 0;
        for (var i = 0; i < input.Length; i++)
        {
            switch (input[i])
            {
                case '\'':
                    if (!IsEscape(input, i))
                        return false;

                    i++;
                    tickCount++;
                    break;

                case ':':
                    var isSeparator = separator < 0 && i > 0 && input[i - 1] != ' ' && i + 1 < input.Length && input[i + 1] != ' ';
                    if (isSeparator)
                    {
                        separator = i;
                        separatorTickCount = tickCount;
                    }

                    break;

                case '[':
                    // The last column is in brackets, so the separator is directly before the bracket.
                    var first = input[..i];
                    while (!first.IsEmpty && IsWhiteSpace(first[^1]))
                        first = first[..^1];

                    if (first.Length < 2 || first[^1] != ':' || first[^2] == ' ')
                        return false;

                    firstColumn = Unescape(first[..^1], tickCount);
                    var last = input[i..];
                    return TryReadBracketColumn(ref last, out lastColumn) && SkipWhiteSpaces(last).IsEmpty;

                case ']' or '#':
                    return false;
            }
        }

        if (separator < 0)
        {
            firstColumn = Unescape(input, tickCount);
            return true;
        }

        firstColumn = Unescape(input[..separator], separatorTickCount);
        lastColumn = Unescape(input[(separator + 1)..], tickCount - separatorTickCount);
        return true;
    }

    /// <summary>
    /// Read a last column without inner brackets. The input has only the column.
    /// </summary>
    private static bool TryReadSimpleColumn(ReadOnlySpan<char> input, out ReadOnlySpan<char> column)
    {
        column = ReadOnlySpan<char>.Empty;
        input = input.TrimEnd(' ');
        if (input.IsEmpty || input[0] == ' ' || !TryGetNameLength(input, out var length, out var tickCount) || length != input.Length)
            return false;

        column = Unescape(input, tickCount);
        return true;
    }

    /// <summary>
    /// Read a column in inner brackets. A colon and the outer spaces are a part of the name.
    /// </summary>
    private static bool TryReadBracketColumn(scoped ref ReadOnlySpan<char> rest, out ReadOnlySpan<char> column)
    {
        column = ReadOnlySpan<char>.Empty;
        var name = rest[1..];
        if (!TryGetNameLength(name, out var length, out var tickCount) || length == name.Length || name[length] != ']')
            return false;

        rest = name[(length + 1)..];
        name = name[..length];
        if (name.TrimStart(' ').IsEmpty)
            return false;

        column = Unescape(name, tickCount);
        return true;
    }

    /// <summary>
    /// Get the length of the escaped name up to the first bracket or <c>#</c> without a tick.
    /// </summary>
    private static bool TryGetNameLength(ReadOnlySpan<char> input, out int length, out int tickCount)
    {
        tickCount = 0;
        for (length = 0; length < input.Length; length++)
        {
            var c = input[length];
            if (c is '[' or ']' or '#')
                break;

            if (c == '\'')
            {
                if (!IsEscape(input, length))
                    return false;

                length++;
                tickCount++;
            }
        }

        return true;
    }

    /// <summary>
    /// Is the tick directly before a character that needs a tick?
    /// </summary>
    private static bool IsEscape(ReadOnlySpan<char> input, int tickIndex)
    {
        return tickIndex + 1 < input.Length && input[tickIndex + 1] is '\'' or '[' or ']' or '#';
    }

    /// <summary>
    /// Read a keyword with its brackets, for example <c>[#Data]</c>, and add it to the area.
    /// </summary>
    private static bool TryReadKeyword(ref ReadOnlySpan<char> rest, ref StructuredReferenceArea area)
    {
        var (keyword, keywordArea) = (rest.Length > 3 ? rest[2] : '\0') switch
        {
            'A' => ("[#All]", StructuredReferenceArea.All),
            'D' => ("[#Data]", StructuredReferenceArea.Data),
            'H' => ("[#Headers]", StructuredReferenceArea.Headers),
            'T' when rest[3] == 'o' => ("[#Totals]", StructuredReferenceArea.Totals),
            _ => ("[#This Row]", StructuredReferenceArea.ThisRow),
        };
        if (!rest.StartsWith(keyword))
            return false;

        rest = rest[keyword.Length..];
        area |= keywordArea;
        return true;
    }

    private static bool IsWhiteSpace(char c)
    {
        return c is ' ' or '\n' or '\r';
    }

    /// <summary>
    /// Parse token <see cref="Token.QUOTED_NAME"/>.
    /// </summary>
    /// <returns>The text between the quotes. Two apostrophes in the token are one apostrophe in the name.</returns>
    internal static ReadOnlySpan<char> ParseQuotedName(ReadOnlySpan<char> input)
    {
        var name = input[1..^1];
        return Unescape(name, name.Count('\'') / 2);
    }

    internal static int ParseBookPrefix(ReadOnlySpan<char> input)
    {
        ExtractWorkbookIndex(input, out var index);
        Debug.Assert(index.HasValue);
        return index.Value;
    }

    private static bool IsLetter(char c) => (c is >= 'A' and <= 'Z') || (c is >= 'a' and <= 'z');

    private static Exception Bug()
    {
        throw new InvalidOperationException("Bug in token parser. Token doesn't have expected format.");
    }
}