namespace ClosedXML.Parser.Tests;

/// <summary>
/// Most of tests are taken care of by <see cref="FormulaConverterToR1C1Tests"/>.
/// </summary>
public class FormulaConverterToA1Tests
{
    [Theory]
    [InlineData("RC", 4, 1, "A4")] // References
    [InlineData("R7C", 4, 2, "B$7")]
    [InlineData("R[2]C", 4, 2, "B6")]
    [InlineData("RC5", 4, 2, "$E4")]
    [InlineData("RC[3]", 4, 2, "E4")]
    [InlineData("R[2]C[1]:R[3]C[4]", 4, 3, "D6:G7")]
    [InlineData("C[-2]:C[1]", 4, 3, "A:D")]
    [InlineData("R[-2]:R[6]", 4, 3, "2:10")]
    [InlineData("Sheet4!R[2]C", 4, 2, "Sheet4!B6")] // Sheet reference
    [InlineData("R7C3(TRUE)", 4, 2, "$C$7(TRUE)")] // Cell function
    public void ExternalSheetReference(string r1c1, int row, int col, string a1)
    {
        Assert.Equal(a1, FormulaConverter.ToA1(r1c1, row, col));
    }

    [Theory]
    [InlineData("R[-4]C", 4, 1, "#REF!")]
    [InlineData("R[1048575]C", 2, 1, "#REF!")]
    [InlineData("RC[-4]", 1, 4, "#REF!")]
    [InlineData("RC[5]", 1, 16380, "#REF!")]
    [InlineData("1+R[-4]C(RC)*2", 4, 1, "1+#REF!*2")] // Cell function
    [InlineData("RC[5](1)", 1, 16380, "#REF!")]
    [InlineData("R[-4]C(1)(2)", 4, 1, "#REF!")]
    public void Out_of_bounds_references(string r1c1, int row, int col, string a1)
    {
        Assert.Equal(a1, FormulaConverter.ToA1(r1c1, row, col));
    }

    [Theory]
    [Trait("Issue", "59")]
    [InlineData("B2(1)", "R[-3]C[-3](1)")]
    [InlineData("$C$7(TRUE)", "R7C3(TRUE)")]
    [InlineData("$B7( A1 , $A$1 )", "R[2]C2( R[-4]C[-4] , R1C1 )")]
    [InlineData("F$1()", "R1C[1]()")]
    [InlineData("E5(1)", "RC(1)")]
    [InlineData("1+E5(F6(1))(2)", "1+RC(R[1]C[1](1))(2)")]
    [InlineData("LOG10(1)", "LOG10(1)")]
    public void Cell_function_is_converted_in_both_directions(string a1, string r1c1)
    {
        Assert.Equal(a1, FormulaConverter.ToA1(r1c1, 5, 5));
        Assert.Equal(r1c1, FormulaConverter.ToR1C1(a1, 5, 5));
    }

    [Theory]
    [InlineData("C2:C4", 1, 1, "$B:$D")]
    [InlineData("C[-2]:C4", 1, 4, "B:$D")]
    [InlineData("C2:C[3]", 1, 4, "$B:G")]
    [InlineData("C[2]:C[3]", 1, 4, "F:G")]
    public void Columns_reference(string r1c1, int row, int col, string a1)
    {
        Assert.Equal(a1, FormulaConverter.ToA1(r1c1, row, col));
    }

    [Theory]
    [InlineData("R2:R4", 1, 1, "$2:$4")]
    [InlineData("R[-2]:R4", 4, 1, "2:$4")]
    [InlineData("R2:R[3]", 4, 1, "$2:7")]
    [InlineData("R[2]:R[3]", 4, 1, "6:7")]
    public void Rows_reference(string r1c1, int row, int col, string a1)
    {
        Assert.Equal(a1, FormulaConverter.ToA1(r1c1, row, col));
    }

    // Excel for Windows accepts LET(x1,5,x1+1) with the R1C1 reference style. The result is 6, and the name in the file is _xlpm.x1. The
    // other formulas are not recorded.
    [Theory]
    [Trait("Issue", "78")]
    [InlineData("LET(x1,5,x1+1)", "LET(_xlpm.x1,5,_xlpm.x1+1)")]
    [InlineData("LET(x1,RC,x1+1)", "LET(_xlpm.x1,B2,_xlpm.x1+1)")]
    [InlineData("LET(x1,RC,SUM(x1:R[2]C))", "LET(_xlpm.x1,B2,SUM(_xlpm.x1:B4))")]
    [InlineData("LAMBDA(X1,y,X1*y)(RC,RC[1])", "LAMBDA(_xlpm.X1,y,_xlpm.X1*y)(B2,C2)")]
    [InlineData("LET(xfd1048576,1,xfd1048577,2,xfd1048576+xfd1048577)", "LET(_xlpm.xfd1048576,1,xfd1048577,2,_xlpm.xfd1048576+xfd1048577)")]
    [InlineData("LET(x1,LAMBDA(y,y),x1(RC))", "LET(_xlpm.x1,LAMBDA(y,y),_xlpm.x1(B2))")]
    [InlineData("LET(log10,1,LOG10(log10))", "LET(_xlpm.log10,1,LOG10(_xlpm.log10))")] // The call is the function of Excel.
    [InlineData("LAMBDA(x,[x1],x+x1)(1)", "LAMBDA(x,_xlop.x1,x+_xlpm.x1)(1)")]
    [InlineData("LAMBDA(x,[x1],x1(x))", "LAMBDA(x,_xlop.x1,_xlpm.x1(x))")]
    [InlineData("LAMBDA(x1,x1+1)(1)+x1(1)", "LAMBDA(_xlpm.x1,_xlpm.x1+1)(1)+x1(1)")] // The call is a function of a user.
    [InlineData("LET(x1,x1(1),x1(2))", "LET(_xlpm.x1,x1(1),_xlpm.x1(2))")]
    public void Name_that_is_a_reference_in_A1_has_the_prefix_of_a_parameter(string r1c1, string a1InB2)
    {
        Assert.Equal(a1InB2, FormulaConverter.ToA1(r1c1, 2, 2));
    }

    [Theory]
    [Trait("Issue", "78")]
    [InlineData("LET(x,1,x+1)")]
    [InlineData("LET(x_1,1,x_1+1)")]
    [InlineData("LET(abcd1,1,abcd1+1)")]
    [InlineData("LET(_xlpm.x1,1,_xlpm.x1+1)")]
    [InlineData("LAMBDA(x,[y],x+y)(1)")]
    [InlineData("LAMBDA(x,[x1])")] // The result is a column of a table.
    [InlineData("LET(y,1,LOG10(y)+x1(y))")] // Functions
    [InlineData("SUM([x1],1)+x1(1)")]
    public void Other_name_does_not_change(string formula)
    {
        Assert.Equal(formula, FormulaConverter.ToA1(formula, 2, 2));
    }

    // In the A1 form, `x:y` is the columns X to Y. The names of the R1C1 form are parameters or defined names, so the first one has braces.
    // The results of Excel are not recorded.
    [Theory]
    [Trait("Issue", "83")]
    [InlineData("LET(x,RC,y,RC[1],SUM(x:y))", "LET(x,B2,y,C2,SUM((x):y))")]
    [InlineData("SUM(x:y:z)", "SUM(((x):y):z)")]
    [InlineData("RC:x:y", "(B2:x):y")]
    [InlineData("Sheet1!x:y", "(Sheet1!x):y")]
    [InlineData("Sheet1!x:Sheet1!RC", "(Sheet1!x):Sheet1!B2")]
    [InlineData("RC (x):y:z", "B2 ((x):y):z")]
    [InlineData("x:C1", "(x):$A:$A")]
    [InlineData("XFD:XFD", "(XFD):XFD")]
    [InlineData("SUM(1, x:y ,2)", "SUM(1, (x):y ,2)")]
    public void Range_between_names_that_are_columns_in_A1_has_braces(string r1c1, string a1InB2)
    {
        var a1 = FormulaConverter.ToA1(r1c1, 2, 2);
        Assert.Equal(a1InB2, a1);
        Assert.Equal(a1InB2, FormulaConverter.ToA1(FormulaConverter.ToR1C1(a1, 2, 2), 2, 2));
    }

    [Theory]
    [Trait("Issue", "83")]
    [InlineData("SUM(x:y_1)", "SUM(x:y_1)")]
    [InlineData("SUM(XFE:x)", "SUM(XFE:x)")]
    [InlineData("SUM(cost:y)", "SUM(cost:y)")]
    [InlineData("SUM((x):y)", "SUM((x):y)")]
    [InlineData("SUM(x:RC)", "SUM(x:B2)")]
    [InlineData("SUM(x:Sheet1!RC)", "SUM(x:Sheet1!B2)")] // The sheets from x to Sheet1
    [InlineData("SUM(RC:x)", "SUM(B2:x)")]
    [InlineData("SUM(C:x)", "SUM(B:B:x)")]
    [InlineData("x : y", "x : y")] // The lexer does not read a span with spaces.
    [InlineData("x+y", "x+y")]
    public void Other_range_with_a_name_has_no_braces(string r1c1, string a1InB2)
    {
        Assert.Equal(a1InB2, FormulaConverter.ToA1(r1c1, 2, 2));
    }
}
