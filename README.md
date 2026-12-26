# ClosedXML.Parser

ClosedXML.Parser is a .NET library that parses Excel formulas into an abstract syntax tree (AST). ClosedXML uses it to evaluate formulas and to change references in formulas.

This repository is a fork of [ClosedXML.Parser](https://github.com/ClosedXML/ClosedXML.Parser) by Jan Havlíček. The fork has its own releases, issues and changes. The license is MIT (see [LICENSE.txt](https://github.com/BitBindle/closedxml.parser/blob/develop/LICENSE.txt)).

## Package

The `BitBindle.ClosedXML.Parser` package is on nuget.org. The package targets `net10.0`.

```bash
dotnet add package BitBindle.ClosedXML.Parser
```

The package ID differs from the ID of the upstream package (`ClosedXML.Parser`). The assembly name and the namespaces stay `ClosedXML.Parser`. A project cannot reference both packages, because they contain the same assembly name. The upstream `ClosedXML` package depends on the upstream `ClosedXML.Parser` package. The fork does not support a project that uses both `ClosedXML` and this package.

## How to use

1. Implement the `IAstFactory<TScalarValue, TNode, TContext>` interface. The parser calls the factory for each part of the formula, and the factory creates your nodes.
2. Call a parse method:
   * `FormulaParser<TScalarValue, TNode, TContext>.CellFormulaA1("SUM(A1, 2)", context, factory)`
   * `FormulaParser<TScalarValue, TNode, TContext>.CellFormulaR1C1("SUM(R1C1, 2)", context, factory)`

The library also has these helpers:

* `FormulaConverter` changes a formula from A1 to R1C1 and from R1C1 to A1. Its `ModifyA1` method changes a formula with a factory that you give, for example a subclass of `RefModVisitor`.
* `ReferenceParser` parses a reference, for example `Sheet1!A1:B2`.
* `NameUtils` finds when a sheet name needs quotes in a formula.

The `ClosedXML.Parser.Ast` project has a simple AST and a factory. The tests use it. It shows how to implement `IAstFactory`.

## Goals

* __Performance__: ClosedXML must parse formulas fast and with few allocations.
* __Evaluation__: The parser creates an abstract syntax tree, not a concrete syntax tree. The goal is the evaluation of formulas.
* __Multi-use__: Formulas are mostly in cells, but other parts of a workbook have formulas with different grammar rules, for example sparklines and data validation.
* __A1 and R1C1 notation__: The parser reads formulas in A1 and R1C1 notation. For example, `SUM(R5)` is the sum of cell `R5` in A1 notation, but the sum of row 5 in R1C1 notation.

## Design

The official source of the grammar is [MS-XLSX](https://learn.microsoft.com/en-us/openspecs/office_standards/ms-xlsx/2c5dee00-eff2-4b22-92b6-0738acd4475e), chapter 2.2.2 Formulas. A copy is in [MS-XLSX-parser-grammar.abnf](https://github.com/BitBindle/closedxml.parser/blob/develop/MS-XLSX-parser-grammar.abnf). A parser generator can not use this grammar directly: it has ambiguities, and its rules do not show the operator precedence.

The ANTLR4 grammar in `src/ClosedXML.ANTLR` is the source of truth for the lexer and the parser:

* __Lexer__: `ClosedXML.Parser.LexerGenerator` generates the tables of a DFA lexer from the ANTLR lexer grammar (see [Generate the lexer](#generate-the-lexer)). It is approximately two times faster than the ANTLR lexer.
* __Parser__: `FormulaParser` is a recursive descent parser. It follows the rules of the ANTLR parser grammar, but it does not use ANTLR at runtime.

### Performance

The ENRON data set has 946320 formulas. The recursive descent parser with the DFA lexer parses them in approximately 1.8 seconds in Release mode. That is approximately 2 μs for each formula.

### Limitations

The primary goal is to parse the formulas in a file, not the formulas that a user types. The formula in the file is not always the same as the formula that Excel shows. For example:

* The `IFS` function is a future function. The file has `_xlfn.IFS`, but the user sees `IFS`.
* In a structured reference, the user sees `@` for the current row. The file has the `[#This Row]` specifier.

Thus:

* An external reference must use the index of an external file, for example `[5]`.
* Other formula grammars, for example `[1]!'Some name in external wb'`, are out of scope.

The maximum of nesting levels depends on the stack of the thread. If the stack does not have sufficient space for the next level, the parser throws `ParsingException`. The runtime keeps the last 128 KB of the stack free, so a thread with a stack of 1 MB or more parses much more than the 64 nesting levels of Excel.

## Development

[AGENTS.md](https://github.com/BitBindle/closedxml.parser/blob/develop/AGENTS.md) gives the rules for each change, and the commands to build, test and check the code. The short form:

```bash
dotnet build ClosedXML.Parser.slnx --configuration Release
```

```bash
dotnet test src/ClosedXML.Parser.Tests/ClosedXML.Parser.Tests.csproj --configuration Release --no-build
```

The base branch is `develop`. The CI workflow builds and tests each pull request to `develop`. A person starts the release workflow on `develop`.

### Testing strategy

* Some tokens have data for a node, for example `A1_CELL` `C5` gives row 5 and column 3. The `Lexers` folder has test classes for most of these tokens, for example `A1CellTokenTests.cs`.
* The `Rules` folder has test classes for the parser rules, for example `CellReferenceRuleTests.cs`. Each test class has combinations of the rule, and it compares the result with the AST nodes.
* `DataSetTests.cs` has the data set tests. Each test parses each formula in `data/<set>/formulas.csv`. The parse must fail for the formulas in the `known-fails.csv` and `invalid-external-cell-reference.csv` files of the set, if the set has them. The parse must not fail for the other formulas. The tests do not check the AST. The CSV files have one column.
* `AntlrCompatibilityTests.cs` makes sure that the DFA lexer gives the same tokens as the ANTLR lexer.

Use the [vscode-antlr4](https://github.com/mike-lischke/vscode-antlr4/blob/master/doc/grammar-debugging.md) extension to debug the ANTLR grammar.

### Generate the lexer

The project `ClosedXML.Parser.LexerGenerator` reads the ANTLR grammar of the lexer. It writes one table of a deterministic finite automaton (DFA) for the A1 references and one table for the R1C1 references.

1. Change `src/ClosedXML.ANTLR/FormulaLexer.g4`. The generator reads only the syntax that this file uses. It gives an error for other syntax.
2. Generate `src/ClosedXML.ANTLR/FormulaLexer.cs` with ANTLR 4.13.1. The tests compare the tokens of the two lexers. ANTLR needs Java. Its tool is the file [antlr-4.13.1-complete.jar](https://www.antlr.org/download/antlr-4.13.1-complete.jar).

   ```bash
   java -jar antlr-4.13.1-complete.jar -Dlanguage=CSharp src/ClosedXML.ANTLR/FormulaLexer.g4
   ```

   ANTLR also writes the file `FormulaLexer.interp`. The repository does not need it.
3. Run the generator in the directory of the repository:

   ```bash
   dotnet run --project src/ClosedXML.Parser.LexerGenerator -- .
   ```

4. Commit the changed files with the grammar:

   * `FormulaLexer.cs` and `FormulaLexer.tokens` in `src/ClosedXML.ANTLR`.
   * `RolexA1Dfa.cs` and `RolexR1C1Dfa.cs` in `src/ClosedXML.Parser/Rolex`. A test fails if the tables are different from the output of the generator.

5. If you add, remove or move a token, the numbers of the tokens change. Then also change `src/ClosedXML.Parser/Token.cs`, and generate `src/ClosedXML.ANTLR/FormulaParser.cs` with ANTLR.

The grammar has two sections of local references. The *Local R1C1 References* section is a comment, because ANTLR reads the A1 references. The generator reads this section for the R1C1 table.

[Rolex](https://www.codeproject.com/Articles/5257489/Rolex-Unicode-Enabled-Lexer-Generator-in-Csharp) made the first tables. The format of the tables and the name of the folder come from it.

## Resources

* [MS-XLSX](https://learn.microsoft.com/en-us/openspecs/office_standards/ms-xlsx/2c5dee00-eff2-4b22-92b6-0738acd4475e), chapter 2.2.2 Formulas
* [Simplified XLParser grammar](https://github.com/spreadsheetlab/XLParser/blob/master/doc/ebnf.pdf) and [tokens](https://github.com/spreadsheetlab/XLParser/blob/master/doc/tokens.pdf)
* [Getting Started With ANTLR in C#](https://tomassetti.me/getting-started-with-antlr-in-csharp/)
