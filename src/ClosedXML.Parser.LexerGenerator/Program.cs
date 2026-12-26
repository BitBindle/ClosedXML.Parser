namespace ClosedXML.Parser.LexerGenerator;

/// <summary>
/// Writes the lexer tables of the parser from the ANTLR grammar.
/// </summary>
public static class Program
{
    private const string GrammarPath = "src/ClosedXML.ANTLR/FormulaLexer.g4";

    private const string TableDirectory = "src/ClosedXML.Parser/Rolex";

    public static async Task<int> Main(string[] args)
    {
        if (args.Length != 1 || !File.Exists(Path.Combine(args[0], GrammarPath)))
        {
            await Console.Error.WriteLineAsync("Usage: dotnet run --project src/ClosedXML.Parser.LexerGenerator -- <directory of the repository>");
            return 1;
        }

        foreach (var (fileName, content) in Generate(await File.ReadAllTextAsync(Path.Combine(args[0], GrammarPath))))
            await File.WriteAllTextAsync(Path.Combine(args[0], TableDirectory, fileName), content);

        return 0;
    }

    /// <summary>
    /// Get the names and the contents of the generated files.
    /// </summary>
    /// <param name="grammarText">The text of <c>FormulaLexer.g4</c>.</param>
    public static IEnumerable<(string FileName, string Content)> Generate(string grammarText)
    {
        yield return GenerateFile("RolexA1Dfa", LexerGrammar.ReadA1(grammarText));
        yield return GenerateFile("RolexR1C1Dfa", LexerGrammar.ReadR1C1(grammarText));

        static (string, string) GenerateFile(string className, LexerGrammar grammar)
        {
            return ($"{className}.cs", TableWriter.Write(className, grammar, LexerAutomaton.Create(grammar)));
        }
    }
}
