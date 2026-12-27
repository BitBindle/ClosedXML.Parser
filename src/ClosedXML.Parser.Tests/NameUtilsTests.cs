using System.Collections;
using System.Globalization;
using System.Text;
using Xunit.Abstractions;

namespace ClosedXML.Parser.Tests;

public class NameUtilsTests
{
    private readonly ITestOutputHelper _output;

    public NameUtilsTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Theory]
    [Trait("Issue", "23")]
    [InlineData("", "O'Brien", "'O''Brien'")]
    [InlineData("=SUM(", "O'Brien", "=SUM('O''Brien'")]
    [InlineData("'", "a''b", "''a''''b'")]
    [InlineData("=SUM(", "Sheet", "=SUM(Sheet")]
    public void Escape_name_doubles_only_quotes_of_appended_name(string text, string sheet, string expected)
    {
        // The builder can contain text before the name, and the method must not change that text.
        var sb = NameUtils.EscapeName(new StringBuilder(text), sheet);

        Assert.Equal(expected, sb.ToString());
    }

    [Theory]
    [Trait("Issue", "22")]
    [InlineData("Sheet")]
    [InlineData("O'Brien")]
    [InlineData("'a''b'")]
    [InlineData("Q3")]
    [InlineData("My Sheet")]
    [InlineData("")]
    public void Format_sheet_reference_gives_same_text_as_string_builder(string sheet)
    {
        // The span method and the StringBuilder method must write the same sheet prefix.
        var expected = new StringBuilder().AppendSheetReference(sheet).ToString();
        Span<char> buffer = stackalloc char[NameUtils.GetMaxSheetReferenceLength(sheet)];

        var length = NameUtils.FormatSheetReference(buffer, sheet);

        Assert.Equal(expected, buffer[..length].ToString());
    }

    [Theory]
    [InlineData("A", false)] // First char - Letter-like
    [InlineData("Z", false)]
    [InlineData("㝳", false)]
    [InlineData("㏝", false)]
    [InlineData(" ", true)] // First char - non-letter-like
    [InlineData(".", true)]
    [InlineData("^", true)]
    [InlineData("!", true)]
    [InlineData("+", true)]
    [InlineData("0", true)]
    [InlineData("㏞", true)]
    [InlineData("😁", true)] // Symbol, non base multilingual plane
    [InlineData("AZ", false)] // Subsequent char - letter-like
    [InlineData("A0", false)] // Subsequent char - number-like
    [InlineData("A.", false)] // Subsequent char - symbol-like
    [InlineData("A!", true)] // Subsequent char - other
    [InlineData("A+A", true)]
    [InlineData("A😁", true)]
    public void Name_should_be_quoted_when_first_char_is_letter_and_rest_letter_number_or_symbol(string sheetName, bool shouldBeQuoted)
    {
        Assert.Equal(shouldBeQuoted, NameUtils.ShouldQuote(sheetName));
    }

    [Theory]
    [Trait("Issue", "6")]
    [InlineData("Q3")]
    [InlineData("a1")]
    [InlineData("A01")]
    [InlineData("XFD1048576")]
    [InlineData("xfd1")]
    public void Name_that_reads_as_A1_reference_should_be_quoted(string sheetName)
    {
        // Without the quotes, the name is a reference to a cell, for example Q3!A1.
        Assert.True(NameUtils.ShouldQuote(sheetName));
    }

    [Theory]
    [Trait("Issue", "6")]
    [InlineData("R")]
    [InlineData("C")]
    [InlineData("RC")]
    [InlineData("rc")]
    [InlineData("R1C1")]
    [InlineData("R12")]
    [InlineData("C3")]
    [InlineData("RC5")]
    [InlineData("R2C")]
    public void Name_that_reads_as_R1C1_reference_should_be_quoted(string sheetName)
    {
        // A formula in R1C1 notation reads these names as references.
        Assert.True(NameUtils.ShouldQuote(sheetName));
    }

    [Theory]
    [Trait("Issue", "63")]
    [InlineData("TRUE", true)]
    [InlineData("FALSE", true)]
    [InlineData("true", true)]
    [InlineData("False", true)]
    [InlineData("TRUE1", false)]
    [InlineData("TRUEX", false)]
    [InlineData("_FALSE", false)]
    public void Name_that_reads_as_logical_value_should_be_quoted(string sheetName, bool shouldBeQuoted)
    {
        Assert.Equal(shouldBeQuoted, NameUtils.ShouldQuote(sheetName));
    }

    [Theory]
    [Trait("Issue", "6")]
    [InlineData("1")]
    [InlineData("2023")]
    [InlineData("9Sheet")]
    public void Name_that_starts_with_digit_should_be_quoted(string sheetName)
    {
        Assert.True(NameUtils.ShouldQuote(sheetName));
    }

    [Theory]
    [Trait("Issue", "61")]
    [InlineData("\nab", true)]
    [InlineData("\rab", true)]
    [InlineData("\n", true)]
    [InlineData("a\nb", false)]
    public void Name_that_starts_with_line_break_should_be_quoted(string sheetName, bool shouldBeQuoted)
    {
        // Without the quotes, the line break is a part of the token before the name.
        Assert.Equal(shouldBeQuoted, NameUtils.ShouldQuote(sheetName));
    }

    [Theory]
    [Trait("Issue", "6")]
    [InlineData("A0")] // Row 0 does not exist.
    [InlineData("XFE1")] // The last column is XFD.
    [InlineData("A1048577")] // The last row is 1048576.
    [InlineData("ABCD1")]
    [InlineData("Q3Sales")]
    [InlineData("RCX")]
    [InlineData("CR")]
    [InlineData("Sheet1")]
    public void Name_that_is_not_reference_should_not_be_quoted(string sheetName)
    {
        Assert.False(NameUtils.ShouldQuote(sheetName));
    }

    /// <summary>
    /// Results of Excel 16 for Windows. The function ADDRESS and the formulas after a rename of a sheet write the names.
    /// </summary>
    [Theory]
    [InlineData("R2D2", true)]
    [InlineData("C3PO", true)]
    [InlineData("C1R1_", true)]
    [InlineData("R1_", true)]
    [InlineData("A01", true)]
    [InlineData("FY2024", true)]
    [InlineData("A1.B2.A1", true)]
    [InlineData("A1.B2.R1C2", true)]
    [InlineData("A1.B2..R1C1", true)]
    [InlineData("R1.R1C1", true)]
    [InlineData("C2.R1C1", true)]
    [InlineData("R01C1", true)]
    [InlineData("R1048576C1048577", true)]
    [InlineData("RC16385", true)]
    [InlineData("R000C1", false)]
    [InlineData("R00C0", false)]
    [InlineData("R00C999999999999999999", false)]
    [InlineData("R0C01", false)]
    [InlineData("R1048577C16384", false)]
    [InlineData("A1.B2.R1C1", false)]
    [InlineData("A1.B2.R1C1foo", false)]
    [InlineData("R1.R1C1foo", true)]
    [InlineData("R1.R2C2", false)]
    [InlineData("R1..R1C1", false)]
    [InlineData("R1048577.R1C1", false)]
    [InlineData("C16385.R1C1", false)]
    [InlineData("RR", false)]
    [InlineData("CC", false)]
    [InlineData("A1B", false)]
    [InlineData("A1.5", false)]
    [InlineData("A_1", false)]
    [InlineData("XFD1048577", false)]
    [InlineData("A1.X1", true)]
    [InlineData("A1..X1", true)]
    [InlineData("A1...X1", true)]
    public void Name_that_starts_with_reference_has_quotes_as_in_excel(string sheetName, bool shouldBeQuoted)
    {
        Assert.Equal(shouldBeQuoted, NameUtils.ShouldQuote(sheetName));
    }

    /// <summary>
    /// The results of Excel for these names are not recorded. The names C0 and RC0 have quotes for the R1C1 lexer.
    /// </summary>
    [Theory]
    [InlineData("C0", true)]
    [InlineData("rc0", true)]
    [InlineData("C00", false)]
    [InlineData("R0", false)]
    [InlineData("R1C1R", true)]
    [InlineData("rc2x", true)]
    [InlineData("R0x", false)]
    [InlineData("RC16385x", false)]
    [InlineData("A1.", false)]
    public void Name_that_starts_with_reference_has_quotes_by_the_same_rule(string sheetName, bool shouldBeQuoted)
    {
        Assert.Equal(shouldBeQuoted, NameUtils.ShouldQuote(sheetName));
    }

    [Theory]
    [InlineData("R000C1")]
    [InlineData("R0C01")]
    [InlineData("R1048577C16384")]
    [InlineData("C16385x")]
    [InlineData("C00")]
    [InlineData("R0")]
    [InlineData("R0C")]
    [InlineData("A1.B2.R1C1")]
    public void Name_without_quotes_is_a_sheet_name_in_both_reference_styles(string sheetName)
    {
        Assert.False(NameUtils.ShouldQuote(sheetName));

        var formulaR1C1 = FormulaConverter.ToR1C1($"{sheetName}!B3", 1, 1);
        Assert.Equal($"{sheetName}!R[2]C[1]", formulaR1C1);
        Assert.Equal($"{sheetName}!B3", FormulaConverter.ToA1(formulaR1C1, 1, 1));

        var span = FormulaConverter.ToR1C1($"SUM({sheetName}:Y!A1,X:{sheetName}!A1)", 1, 1);
        Assert.Equal($"SUM({sheetName}:Y!RC,X:{sheetName}!RC)", span);
        Assert.Equal($"SUM({sheetName}:Y!A1,X:{sheetName}!A1)", FormulaConverter.ToA1(span, 1, 1));
    }

    [Theory]
    [InlineData("C0")]
    [InlineData("RC0")]
    public void Name_that_the_lexer_reads_as_a_reference_stays_a_sheet_of_a_3D_reference(string sheetName)
    {
        var span = FormulaConverter.ToR1C1($"SUM('{sheetName}:Y'!A1)", 1, 1);
        Assert.Equal($"SUM('{sheetName}:Y'!RC)", span);
        Assert.Equal($"SUM('{sheetName}:Y'!A1)", FormulaConverter.ToA1(span, 1, 1));
    }

    [Fact]
    public void Empty_name_is_not_valid_sheet_name()
    {
        Assert.False(NameUtils.IsSheetNameValid(string.Empty));
    }

    [Fact]
    public void Sheet_name_can_have_at_most_31_chars()
    {
        Assert.True(NameUtils.IsSheetNameValid(new string('A', 31)));
        Assert.False(NameUtils.IsSheetNameValid(new string('A', 32)));
    }

    [Theory]
    [InlineData("*", false)]
    [InlineData("/", false)]
    [InlineData(":", false)]
    [InlineData("?", false)]
    [InlineData("[", false)]
    [InlineData("\\", false)]
    [InlineData("]", false)]
    [InlineData("name", true)]
    [InlineData(" ", true)]
    public void Sheet_name_without_forbidden_chars(string name, bool isValid)
    {
        Assert.Equal(isValid, NameUtils.IsSheetNameValid(name));
    }

    [Theory(Skip = "Used to generate bitmask for the quotation.")]
    [InlineData(@"ident-sheet-first.txt")]
    [InlineData(@"ident-sheet-next.txt")]
    public void Generate_sheet_quotation_data(string path)
    {
        // Files were generated by AutoHotKey script that changed the name of a sheet and checked formula
        // referencing the sheet. There is no obvious pattern. Codepoints from Unicode 5.2+ are always quoted,
        // at least for BMP. Other than that, MS folk creativity at work.
        // The invalid code points for sheet name are not in the file: * 2A,/ 2F,: 3A,? 3F,[ 5B,\ 5C,] 5D
        var codepointQuoted = new BitArray(0x10000);
        foreach (var line in File.ReadAllLines(path))
        {
            var codepoint = int.Parse(line[..4], NumberStyles.HexNumber);
            var isQuoted = line[5..] switch
            {
                "YES" => true,
                "NO" => false,
                _ => throw new NotSupportedException(line)
            };
            codepointQuoted[codepoint] = isQuoted;
        }

        var intArray = new int[65536 / 32];
        codepointQuoted.CopyTo(intArray, 0);
        _output.WriteLine(string.Join(", ", intArray.Select(x => "0x" + x.ToString("X8"))));
    }
}