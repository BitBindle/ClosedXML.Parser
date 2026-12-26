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
        using var cancellation = new CancellationTokenSource();
        Console.CancelKeyPress += Cancel;
        try
        {
            return await RunAsync(args, cancellation.Token);
        }
        catch (OperationCanceledException)
        {
            return 1;
        }
        catch (FormatException ex)
        {
            // The grammar has an error.
            await Console.Error.WriteLineAsync(ex.Message.AsMemory(), cancellation.Token);
            return 1;
        }
        finally
        {
            Console.CancelKeyPress -= Cancel;
        }

        void Cancel(object? sender, ConsoleCancelEventArgs e)
        {
            e.Cancel = true;
            cancellation.Cancel();
        }
    }

    /// <summary>
    /// Write the tables of a repository.
    /// </summary>
    /// <param name="args">The directory of the repository.</param>
    /// <param name="cancellationToken">Stops the read of the grammar and the write of the tables.</param>
    /// <returns>The exit code. It is not 0 if the arguments have no repository.</returns>
    public static async Task<int> RunAsync(string[] args, CancellationToken cancellationToken)
    {
        if (args.Length != 1 || !File.Exists(Path.Combine(args[0], GrammarPath)))
        {
            await Console.Error.WriteLineAsync("Usage: dotnet run --project src/ClosedXML.Parser.LexerGenerator -- <directory of the repository>".AsMemory(), cancellationToken);
            return 1;
        }

        // An error of the grammar must not change only one of the tables.
        var files = Generate(await File.ReadAllTextAsync(Path.Combine(args[0], GrammarPath), cancellationToken)).ToList();
        foreach (var (fileName, content) in files)
            await File.WriteAllTextAsync(Path.Combine(args[0], TableDirectory, fileName), content, cancellationToken);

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
