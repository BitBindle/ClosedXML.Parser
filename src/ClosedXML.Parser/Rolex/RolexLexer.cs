using System.Collections.Generic;
using System;

namespace ClosedXML.Parser.Rolex;

internal class RolexLexer
{
    /// <summary>
    /// A value for an unpaired surrogate. No DFA transition accepts a negative value, thus the
    /// lexer gives an error token. The DFA tables accept the surrogate range U+D800..U+DFFF as a
    /// part of a name, so the lexer must not give the surrogate itself to the DFA.
    /// </summary>
    private const int UnpairedSurrogate = -1;

    private const int MaxInitialCapacity = 256;

    /// <summary>
    /// Get all tokens for a formula. Use A1 semantic. If there is an error, add token with an error symbol at the end or EOF token at the end.
    /// </summary>
    /// <param name="formula">Formula to parse.</param>
    public static List<Token> GetTokensA1(ReadOnlySpan<char> formula)
    {
        return GetTokens(formula, RolexA1Dfa.DfaTable);
    }

    /// <summary>
    /// Get all tokens for a formula. Use R1C1 semantic. If there is an error, add token with an error symbol at the end or EOF token at the end.
    /// </summary>
    /// <param name="formula">Formula to parse.</param>
    public static List<Token> GetTokensR1C1(ReadOnlySpan<char> formula)
    {
        return GetTokens(formula, RolexR1C1Dfa.DfaTable);
    }

    /// <summary>
    /// Get the first tokens of a formula into <paramref name="tokens"/>. Use A1 semantic. The
    /// lexer stops when the buffer is full. If the buffer becomes full before the end of the
    /// formula, the last token is not EOF.
    /// </summary>
    /// <param name="formula">Formula to parse.</param>
    /// <param name="tokens">The buffer for the tokens.</param>
    /// <returns>The number of tokens in the buffer.</returns>
    public static int GetTokensA1(ReadOnlySpan<char> formula, Span<Token> tokens)
    {
        var count = 0;
        var failedLoop = FailedLoop.None;
        for (var i = 0; i < formula.Length;)
        {
            if (count == tokens.Length)
                return count;

            var (symbolId, length) = GetToken(formula, i, RolexA1Dfa.DfaTable, ref failedLoop);
            tokens[count++] = new Token(symbolId, i, length);
            if (symbolId < 0)
                return count;

            i += length;
        }

        if (count == tokens.Length)
            return count;

        tokens[count++] = Token.EofSymbol(formula.Length);
        return count;
    }

    /// <summary>
    /// Does a token start at the <paramref name="index"/> of the formula? Use A1 semantic. The lexer reads only the tokens before the index.
    /// </summary>
    public static bool IsTokenStartA1(ReadOnlySpan<char> formula, int index)
    {
        var failedLoop = FailedLoop.None;
        for (var i = 0; i <= index;)
        {
            if (i == index)
                return true;

            var (symbolId, length) = GetToken(formula, i, RolexA1Dfa.DfaTable, ref failedLoop);

            // The text has no token here, so the lexer can't read the text after it.
            if (symbolId < 0)
                return false;

            i += length;
        }

        return false;
    }

    /// <summary>
    /// Is the text a <see cref="Token.NAME"/> token in a formula with A1 references and in a formula with R1C1 references?
    /// </summary>
    public static bool IsName(ReadOnlySpan<char> text)
    {
        return IsNameA1(text) && IsNameR1C1(text);
    }

    /// <summary>
    /// Is the text a <see cref="Token.NAME"/> token in a formula with A1 references?
    /// </summary>
    public static bool IsNameA1(ReadOnlySpan<char> text)
    {
        return IsName(text, RolexA1Dfa.DfaTable);
    }

    /// <summary>
    /// Is the text a <see cref="Token.NAME"/> token in a formula with R1C1 references?
    /// </summary>
    public static bool IsNameR1C1(ReadOnlySpan<char> text)
    {
        return IsName(text, RolexR1C1Dfa.DfaTable);
    }

    private static bool IsName(ReadOnlySpan<char> text, DfaEntry[] dfaTable)
    {
        var failedLoop = FailedLoop.None;
        return !text.IsEmpty && GetToken(text, 0, dfaTable, ref failedLoop) == (Token.NAME, text.Length);
    }

    private static List<Token> GetTokens(ReadOnlySpan<char> formula, DfaEntry[] lexerDfa)
    {
        var tokens = new List<Token>(GetInitialCapacity(formula.Length));
        var failedLoop = FailedLoop.None;
        for (var i = 0; i < formula.Length;)
        {
            var (symbolId, length) = GetToken(formula, i, lexerDfa, ref failedLoop);
            tokens.Add(new Token(symbolId, i, length));
            if (symbolId < 0)
            {
                return tokens;
            }

            i += length;
        }

        tokens.Add(Token.EofSymbol(formula.Length));
        return tokens;
    }

    /// <summary>
    /// Estimate the number of tokens, so that the list does not grow for most formulas. In the
    /// Enron and EUSES formulas, a token has 2.9 chars on average and the half of the formula
    /// length is sufficient for 92 % of formulas. The cap limits the memory for long formulas.
    /// </summary>
    private static int GetInitialCapacity(int formulaLength)
    {
        return Math.Min(formulaLength / 2 + 1, MaxInitialCapacity);
    }

    /// <summary>
    /// Read the code point at <paramref name="index"/> and move the index after it.
    /// </summary>
    /// <returns>The code point, or <see cref="UnpairedSurrogate"/> for a surrogate that is not part of a pair.</returns>
    private static int Next(ReadOnlySpan<char> input, ref int index)
    {
        var c = input[index++];
        if (char.IsHighSurrogate(c))
        {
            if (index < input.Length && char.IsLowSurrogate(input[index]))
                return char.ConvertToUtf32(c, input[index++]);

            return UnpairedSurrogate;
        }

        if (char.IsLowSurrogate(c))
            return UnpairedSurrogate;

        return c;
    }

    /// <summary>
    /// Get the token that starts at <paramref name="startIdx"/>. It is the longest token, except for
    /// some whitespaces before an operand and for some names before a colon. The whitespaces are a separate
    /// SPACE token, if one of them is a space or if they are at the start of the formula.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The INTRA_TABLE_REFERENCE token includes the whitespaces before the bracket. Thus the longest
    /// token of <c> [1]Sheet1!A1</c> is <c> [1]</c>, a column with the name <c>1</c>. But the prefix
    /// of a different workbook starts at the bracket, and the space is the intersection operator or
    /// is at the start of the formula. No formula has a sheet name or a <c>!</c> directly after a
    /// structured reference, so the text has only one meaning.
    /// </para>
    /// <para>
    /// A sheet name can start with a line break. Thus the text <c> [1]\n:Sheet1!A1</c> has two meanings:
    /// a range that starts with a column, and a range of sheets. It is a range that starts with a
    /// column, so a token before a colon does not change.
    /// </para>
    /// <para>
    /// The SPILL token includes the whitespaces before the <c>#</c>. Thus the longest token of
    /// <c> #N/A</c> is <c> #</c>. No formula has a name directly after a spill operator, so this text
    /// also has only one meaning.
    /// </para>
    /// <para>
    /// A name can have the text of a column. Thus the longest token of <c>tax:A3</c> is <c>tax:A</c>, a range of columns. But no
    /// formula has a part of a cell directly after a range. So the text is a range from the name <c>tax</c> to the cell <c>A3</c>.
    /// Excel refuses <c>tax:tbl[Amount]</c>, so the text of a column before a bracket stays a part of the range.
    /// In an R1C1 formula, <c>C1:C2_x</c> is a range from the column <c>C1</c> to the name <c>C2_x</c>.
    /// </para>
    /// <para>
    /// No token of the tables has only line breaks. An operator, a brace and a structured reference
    /// include the line breaks around them. If the line breaks at the start of the formula are not in
    /// such a token, the lexer reads them as a SPACE token. Thus <c>\nSheet1!A1</c> refers to the sheet
    /// <c>Sheet1</c>, as <c>1+\nSheet1!A1</c>. The sheet prefix of <c>\n!A1</c> is an exception. It
    /// refers to a sheet with a name of line breaks.
    /// </para>
    /// </remarks>
    private static (int SymbolId, int Length) GetToken(ReadOnlySpan<char> input, int startIdx, DfaEntry[] dfaTable, ref FailedLoop failedLoop)
    {
        // Most tokens do not start with a whitespace.
        if (input[startIdx] is ' ' or '\r' or '\n')
            return GetTokenAtWhitespace(input, startIdx, dfaTable, ref failedLoop);

        var token = GetLongestToken(input, startIdx, dfaTable, ref failedLoop);
        return token.SymbolId == Token.A1_SPAN_REFERENCE && char.IsAsciiLetter(input[startIdx])
            ? GetTokenAtColumns(input, startIdx, token.Length, dfaTable, ref failedLoop)
            : token;
    }

    /// <summary>
    /// Get the token that starts at the range of columns at <paramref name="startIdx"/>. An R1C1 formula can also have a range of rows
    /// here. If the text after the colon has a longer operand than the second column, the token ends before the colon. The rule is in the
    /// remarks of <see cref="GetToken"/>.
    /// </summary>
    private static (int SymbolId, int Length) GetTokenAtColumns(ReadOnlySpan<char> input, int startIdx, int length, DfaEntry[] dfaTable, ref FailedLoop failedLoop)
    {
        var columns = (Token.A1_SPAN_REFERENCE, length);
        var nextIdx = startIdx + length;

        // An R1C1 reference can have only one column, so it has no colon.
        var nameLength = input.Slice(startIdx, length).IndexOf(':');
        if (nameLength < 0)
            return columns;

        // Most ranges of columns are a complete argument.
        if (nextIdx == input.Length || input[nextIdx] is ',' or ')')
            return columns;

        var lastIdx = startIdx + nameLength + 1;
        var last = GetLongestToken(input, lastIdx, dfaTable, ref failedLoop);
        var isOperand = last.SymbolId is Token.A1_CELL or Token.NAME or Token.REF_FUNCTION_LIST or Token.USER_DEFINED_FUNCTION_NAME;
        return isOperand && lastIdx + last.Length > nextIdx
            ? GetLongestToken(input[..(lastIdx - 1)], startIdx, dfaTable, ref failedLoop)
            : columns;
    }

    /// <summary>
    /// Get the token that starts at the whitespace at <paramref name="startIdx"/>. The rules are in the
    /// remarks of <see cref="GetToken"/>.
    /// </summary>
    private static (int SymbolId, int Length) GetTokenAtWhitespace(ReadOnlySpan<char> input, int startIdx, DfaEntry[] dfaTable, ref FailedLoop failedLoop)
    {
        var token = GetLongestToken(input, startIdx, dfaTable, ref failedLoop);
        var isStart = startIdx == 0;
        var isStartWithoutToken = isStart && token.SymbolId is Token.SINGLE_SHEET_PREFIX or Token.ErrorSymbolId;
        if (token.SymbolId is not (Token.INTRA_TABLE_REFERENCE or Token.SPILL) && !isStartWithoutToken)
            return token;

        var text = input[startIdx..];
        var spaceLength = text.IndexOfAnyExcept(" \r\n");
        if (spaceLength < 0 || (!isStart && !text[..spaceLength].Contains(' ')))
            return token;

        if (isStartWithoutToken)
            return text[spaceLength] == '!' ? token : (Token.SPACE, spaceLength);

        if (token.SymbolId == Token.INTRA_TABLE_REFERENCE)
        {
            // The index of a workbook has only digits. The token has at least one char after the bracket.
            if (!char.IsAsciiDigit(text[spaceLength + 1]) || text[token.Length..].StartsWith(':'))
                return token;
        }

        var operand = GetLongestToken(input, startIdx + spaceLength, dfaTable, ref failedLoop).SymbolId;
        var isSeparate = token.SymbolId == Token.SPILL
            ? operand is Token.REF_CONSTANT or Token.NONREF_ERRORS
            : operand is Token.BOOK_PREFIX or Token.SINGLE_SHEET_PREFIX or Token.SHEET_RANGE_PREFIX;

        return isSeparate ? (Token.SPACE, spaceLength) : token;
    }

    /// <summary>
    /// Get the longest token that starts at <paramref name="startIdx"/>.
    /// </summary>
    /// <param name="input">Formula to parse.</param>
    /// <param name="startIdx">The start of the token.</param>
    /// <param name="dfaTable">The DFA of the lexer.</param>
    /// <param name="failedLoop">
    /// The last failed loop of the previous tokens of the same formula. The method updates it.
    /// </param>
    private static (int SymbolId, int Length) GetLongestToken(ReadOnlySpan<char> input, int startIdx, DfaEntry[] dfaTable, ref FailedLoop failedLoop)
    {
        int dfaState = 0;

        // The index at which the DFA came into the current state. A loop keeps the index.
        var stateStartIndex = startIdx;

        // Best token and its length found so far
        var symbolId = Token.ErrorSymbolId;
        var symbolEndIndex = 0;

        for (var idx = startIdx; idx < input.Length;)
        {
            // A previous scan read the same text from the same state and found no token.
            if (failedLoop.Contains(dfaState, idx))
                return GetBestToken(symbolId, startIdx, symbolEndIndex);

            var chIndex = idx;
            var ch = Next(input, ref idx);

            // We are at some state and are looking for another state
            // That is indicated by a `found` flag.
            int nextDfaState = -1;
            for (var i = 0; i < dfaTable[dfaState].Transitions.Length; ++i)
            {
                DfaTransitionEntry entry = dfaTable[dfaState].Transitions[i];
                bool found = false;
                for (var j = 0; j < entry.PackedRanges.Length; ++j)
                {
                    int first = entry.PackedRanges[j];
                    j++;
                    int last = entry.PackedRanges[j];
                    if (ch <= last)
                    {
                        if (first <= ch)
                        {
                            found = true;
                        }
                        j = int.MaxValue - 1; // Equivalent of a break.
                    }
                }
                if (found)
                {
                    nextDfaState = entry.Destination;
                    i = int.MaxValue - 1; // Equivalent of a break.
                }
            }

            // No valid transition was found from dfaState
            if (nextDfaState == -1)
            {
                if (dfaTable[dfaState].AcceptSymbolId == -1)
                    failedLoop = new FailedLoop(dfaState, stateStartIndex, chIndex);

                return GetBestToken(symbolId, startIdx, symbolEndIndex);
            }

            // There is a valid transition.
            if (nextDfaState != dfaState)
                stateStartIndex = idx;

            dfaState = nextDfaState;
            var currentSymbolId = dfaTable[dfaState].AcceptSymbolId;

            // The substring from startIdx to the current idx are a valid token
            if (currentSymbolId != -1)
            {
                symbolId = currentSymbolId;
                symbolEndIndex = idx;
            }
        }

        // The end of the input also ends a loop without a token.
        if (dfaTable[dfaState].AcceptSymbolId == -1)
            failedLoop = new FailedLoop(dfaState, stateStartIndex, input.Length);

        // If there is no valid symbol, the input has a half-inserted symbol, e.g. `"Text ` without the
        // ending. This method is not called when lexer is at the end of a stream, thus it has to be an error.
        return GetBestToken(symbolId, startIdx, symbolEndIndex);
    }

    private static (int SymbolId, int Length) GetBestToken(int symbolId, int startIndex, int endIndex)
    {
        // If nothing was found, return -2 as an error.
        if (symbolId < 0)
            return (Token.ErrorSymbolId, 0);

        // Adjust symbol because ANTLR and Rolex are 1 off
        return (symbolId + 1, endIndex - startIndex);
    }

    /// <summary>
    /// A part of the formula that a scan read in one DFA state, and after which the scan found no
    /// token. The DFA is deterministic, thus each later scan that comes into the same state in this
    /// part also finds no token. Without this record, the lexer time is quadratic for some formulas.
    /// For example, <c>1</c> is a token and also a character of a sheet name. Thus for each <c>1</c>
    /// in <c>1@1@1@TRUE</c>, the scan looks for the <c>!</c> after a sheet name until the end of the text.
    /// </summary>
    /// <param name="State">The DFA state. The state is not an accept state.</param>
    /// <param name="StartIndex">The index at which the DFA came into the state.</param>
    /// <param name="EndIndex">The index at which the scan failed.</param>
    private readonly record struct FailedLoop(int State, int StartIndex, int EndIndex)
    {
        /// <summary>No scan failed. The DFA has no state with a negative index.</summary>
        public static FailedLoop None => new(-1, 0, 0);

        public bool Contains(int state, int index)
        {
            return state == State && index >= StartIndex && index <= EndIndex;
        }
    }
}
