namespace ClosedXML.Parser.Tests;

public class FormulaConverterToR1C1Tests
{
    [Theory]
    [InlineData("true", "true")]
    [InlineData("FALSE", "FALSE")]
    [InlineData("1", "1")]
    [InlineData("\"Text\"", "\"Text\"")]
    [InlineData("\"\"", "\"\"")]
    [InlineData("#DIV/0!", "#DIV/0!")]
    public void Constants(string a1, string r1c1)
    {
        Assert.Equal(r1c1, FormulaConverter.ToR1C1(a1, 1, 1));
    }

    [Theory]
    [InlineData(" { 1 }   ", " { 1 }   ")]
    [InlineData("{1,2}", "{1,2}")]
    [InlineData("{1;2}", "{1;2}")]
    [InlineData("{ 1, 2;  3, 4 }", "{ 1, 2;  3, 4 }")]
    [InlineData("{TRUE}", "{TRUE}")]
    [InlineData("{ #DIV/0! } ", "{ #DIV/0! } ")]
    [InlineData("{ \"\"}", "{ \"\"}")]
    [InlineData("{ \"Hello world\" }", "{ \"Hello world\" }")]
    public void Array(string a1, string r1c1)
    {
        Assert.Equal(r1c1, FormulaConverter.ToR1C1(a1, 1, 1));
    }

    [Theory]
    [InlineData("SUM((A1:C3) (B2:D4))", "SUM((RC:R[2]C[2]) (R[1]C[1]:R[3]C[3]))")]
    [InlineData("SUM(A1:B2 (A1,B2))", "SUM(RC:R[1]C[1] (RC,R[1]C[1]))")]
    [InlineData("SUM(IF(TRUE,A1:C3) B2:D4)", "SUM(IF(TRUE,RC:R[2]C[2]) R[1]C[1]:R[3]C[3])")]
    [InlineData("SUM(A1:B2 #REF!)", "SUM(RC:R[1]C[1] #REF!)")]
    [InlineData("SUM(A1 #REF!$B$7)", "SUM(RC #REF!)")]
    [InlineData("SUM(A1 #REF! B1)", "SUM(RC #REF! RC[1])")]
    [InlineData("SUM(A1 #REF! (B1))", "SUM(RC #REF! (RC[1]))")]
    [InlineData("SUM(FOO (A1))", "SUM(FOO (RC))")]
    public void Intersection_with_space_in_other_token(string a1, string r1c1)
    {
        Assert.Equal(r1c1, FormulaConverter.ToR1C1(a1, 1, 1));
    }

    [Theory]
    [InlineData("SUM(((A1),B2))", "SUM(((RC),R[1]C[1]))")]
    [InlineData("SUM((A1):B2)", "SUM((RC):R[1]C[1])")]
    [InlineData("SUM(1+((A1) B2))", "SUM(1+((RC) R[1]C[1]))")]
    public void Reference_operator_after_reference_in_braces(string a1, string r1c1)
    {
        // The parser first reads `(A1)` as a value. Then it reads the operator and uses
        // `(A1)` as the first operand of a reference expression. The text must stay in place.
        Assert.Equal(r1c1, FormulaConverter.ToR1C1(a1, 1, 1));
    }

    [Theory]
    [InlineData("SUM(#REF!$B$7)", "SUM(#REF!)")]
    [InlineData("SUM(Sheet!#REF!)", "SUM(Sheet!#REF!)")]
    [InlineData("SUM(#REF!#REF!)", "SUM(#REF!)")]
    public void ErrorNode(string a1, string r1c1)
    {
        Assert.Equal(r1c1, FormulaConverter.ToR1C1(a1, 1, 1));
    }

    [Theory]
    [InlineData("B4", 4, 2, "RC")] // A1 Relative
    [InlineData("B4", 5, 2, "R[-1]C")]
    [InlineData("B4", 4, 1, "RC[1]")]
    [InlineData("B4", 2, 1, "R[2]C[1]")]
    [InlineData("$B4", 4, 2, "RC2")] // A1 Mixed
    [InlineData("B$4", 4, 2, "R4C")]
    [InlineData("$B$4", 9, 7, "R4C2")] // A1 Absolute
    [InlineData("B4:B4", 2, 1, "R[2]C[1]")] // Both are same
    [InlineData("B4:B$4", 2, 1, "R[2]C[1]:R4C[1]")]
    [InlineData("C5:Z14", 2, 6, "R[3]C[-3]:R[12]C[20]")]
    public void Reference(string a1, int row, int col, string r1c1)
    {
        Assert.Equal(r1c1, FormulaConverter.ToR1C1(a1, row, col));
    }

    [Theory]
    [InlineData("'Sheet name'!$D6", 4, 1, "'Sheet name'!R[2]C4")]
    [InlineData("January!$D2", 4, 1, "January!R[-2]C4")]
    [InlineData("'A''B'!$D2", 4, 1, "'A''B'!R[-2]C4")]
    public void SheetReference(string a1, int row, int col, string r1c1)
    {
        Assert.Equal(r1c1, FormulaConverter.ToR1C1(a1, row, col));
    }

    [Theory]
    [InlineData("January:December!$D6", 4, 1, "January:December!R[2]C4")]
    [InlineData("'Johnny''s:Denny''s'!$D6", 4, 1, "'Johnny''s:Denny''s'!R[2]C4")]
    public void Reference3D(string a1, int row, int col, string r1c1)
    {
        Assert.Equal(r1c1, FormulaConverter.ToR1C1(a1, row, col));
    }

    [Theory]
    [InlineData("[74]Sheet5!$D6", 4, 1, "[74]Sheet5!R[2]C4")]
    [InlineData("'[6]Johnny''s house'!$D6", 4, 1, "'[6]Johnny''s house'!R[2]C4")]
    public void ExternalSheetReference(string a1, int row, int col, string r1c1)
    {
        Assert.Equal(r1c1, FormulaConverter.ToR1C1(a1, row, col));
    }

    [Theory]
    [InlineData("[74]Sheet1:Sheet7!$D6", 4, 1, "[74]Sheet1:Sheet7!R[2]C4")]
    [InlineData("'[6]Johnny''s:Danny''s'!$D6", 4, 1, "'[6]Johnny''s:Danny''s'!R[2]C4")]
    public void ExternalReference3D(string a1, int row, int col, string r1c1)
    {
        Assert.Equal(r1c1, FormulaConverter.ToR1C1(a1, row, col));
    }

    [Theory]
    [InlineData("RAND()", 4, 1, "RAND()")]
    [InlineData("RAND(   )  ", 4, 1, "RAND(   )  ")]
    [InlineData("SIN( F8 ) ", 2, 3, "SIN( R[6]C[3] ) ")]
    [InlineData("MOD(F8 ,  $A$1)", 2, 3, "MOD(R[6]C[3] ,  R1C1)")]
    [InlineData("IF(TRUE,,)", 2, 3, "IF(TRUE,,)")]
    public void Function(string a1, int row, int col, string r1c1)
    {
        Assert.Equal(r1c1, FormulaConverter.ToR1C1(a1, row, col));
    }

    [Theory]
    [InlineData("Sheet1!UDF.SHEET.FUNC($F$1)", 4, 1, "Sheet1!UDF.SHEET.FUNC(R1C6)")]
    [InlineData("'Johnny''s'!UDF.SHEET.FUNC($F$1)", 4, 1, "'Johnny''s'!UDF.SHEET.FUNC(R1C6)")]
    [InlineData("Sheet1!UDF.SHEET.FUNC( $F$1  ) ", 4, 1, "Sheet1!UDF.SHEET.FUNC( R1C6  ) ")]
    public void SheetFunction(string a1, int row, int col, string r1c1)
    {
        Assert.Equal(r1c1, FormulaConverter.ToR1C1(a1, row, col));
    }

    [Theory]
    [InlineData("[4]!UDF.SHEET.FUNC($F$1)", 4, 1, "[4]!UDF.SHEET.FUNC(R1C6)")]
    [InlineData("[4]!UDF.SHEET.FUNC( $F$1  )", 4, 1, "[4]!UDF.SHEET.FUNC( R1C6  )")]
    public void ExternalFunction(string a1, int row, int col, string r1c1)
    {
        Assert.Equal(r1c1, FormulaConverter.ToR1C1(a1, row, col));
    }

    [Theory]
    [InlineData("[4]Sheet1!UDF.SHEET.FUNC($F$1)", 4, 1, "[4]Sheet1!UDF.SHEET.FUNC(R1C6)")]
    [InlineData("'[7]Johnny''s'!UDF.SHEET.FUNC($F$1)", 4, 1, "'[7]Johnny''s'!UDF.SHEET.FUNC(R1C6)")]
    [InlineData("[2]Sheet1!F(  ) ", 4, 1, "[2]Sheet1!F(  ) ")]
    [InlineData("[2]Sheet1!F(  $A$2,$F$1 ) ", 4, 1, "[2]Sheet1!F(  R2C1,R1C6 ) ")]
    public void ExternalSheetFunction(string a1, int row, int col, string r1c1)
    {
        Assert.Equal(r1c1, FormulaConverter.ToR1C1(a1, row, col));
    }

    [Theory]
    [Trait("Issue", "61")]
    [InlineData("\nA1", "\nRC")]
    [InlineData("\r\n'Sheet 1'!$B$2", "\r\n'Sheet 1'!R2C2")]
    [InlineData("\nSheet1!A1+1", "\nSheet1!RC+1")]
    [InlineData("\n'\nab'!A1", "\n'\nab'!RC")]
    public void Line_break_at_start_stays(string a1, string r1c1)
    {
        Assert.Equal(r1c1, FormulaConverter.ToR1C1(a1, 1, 1));
        Assert.Equal(a1, FormulaConverter.ToA1(r1c1, 1, 1));
    }

    [Theory]
    [Trait("Issue", "58")]
    [InlineData(" #N/A", " #N/A")]
    [InlineData(" \n #REF!+ #N/A", " \n #REF!+ #N/A")]
    [InlineData("SUM( #N/A , A1  #REF! )", "SUM( #N/A , RC  #REF! )")]
    public void Error_after_space_keeps_space(string a1, string r1c1)
    {
        Assert.Equal(r1c1, FormulaConverter.ToR1C1(a1, 1, 1));
        Assert.Equal(a1, FormulaConverter.ToA1(r1c1, 1, 1));
    }

    [Theory]
    [InlineData("$A$5(TRUE,7)", 10, 15, "R5C1(TRUE,7)")]
    [InlineData("$A$5(TRUE ,  7)", 10, 15, "R5C1(TRUE ,  7)")]
    public void CellFunction(string a1, int row, int col, string r1c1)
    {
        Assert.Equal(r1c1, FormulaConverter.ToR1C1(a1, row, col));
    }

    [Fact]
    [Trait("Issue", "48")]
    public void Lambda_call_after_cell_function_is_converted()
    {
        Assert.Equal("R5C1(1)(R2C2)(3)", FormulaConverter.ToR1C1("$A$5(1)($B$2)(3)", 10, 15));
    }

    [Theory]
    [Trait("Issue", "48")]
    [InlineData("LAMBDA(x,x+$A$1)( $B$2 )", "LAMBDA(x,x+R1C1)( R2C2 )")]
    [InlineData("IF(TRUE,F)($B$2)", "IF(TRUE,F)(R2C2)")]
    [InlineData("(LAMBDA(x,x+$A$1))($B$2)", "(LAMBDA(x,x+R1C1))(R2C2)")]
    [InlineData("SUM(($A$1)(5):$B$2)", "SUM((R1C1)(5):R2C2)")]
    public void Lambda_call_is_converted_in_both_directions(string a1, string r1c1)
    {
        Assert.Equal(r1c1, FormulaConverter.ToR1C1(a1, 10, 15));
        Assert.Equal(a1, FormulaConverter.ToA1(r1c1, 10, 15));
    }

    [Theory]
    [InlineData("[]", 10, 15, "[]")]
    [InlineData("[#Headers]", 10, 15, "[#Headers]")]
    [InlineData("[#Data]", 10, 15, "[#Data]")]
    [InlineData("[#Totals]", 10, 15, "[#Totals]")]
    [InlineData("[#All]", 10, 15, "[#All]")]
    [InlineData("[#This Row]", 10, 15, "[#This Row]")]
    [InlineData("[[#Headers],[#Data]]", 10, 15, "[[#Headers],[#Data]]")]
    [InlineData("[[#Data],[#Totals]]", 10, 15, "[[#Data],[#Totals]]")]
    [InlineData("[Column]", 10, 15, "[Column]")]
    [InlineData("[Space column]", 10, 15, "[Space column]")]
    [InlineData("[[#Data],[Column]]", 10, 15, "[[#Data],[Column]]")]
    [InlineData("[[#Data],[Space column]]", 10, 15, "[[#Data],[Space column]]")]
    [InlineData("[[#Headers],[#Data],[Column]]", 10, 15, "[[#Headers],[#Data],[Column]]")]
    [InlineData("[[#Data],[#Totals],[Space column]]", 10, 15, "[[#Data],[#Totals],[Space column]]")]
    [InlineData("[[#All],[Column 1]:[Column 2]]", 10, 15, "[[#All],[Column 1]:[Column 2]]")]
    [InlineData("[[#Data],[#Totals],[Column 1]:[Column 2]]", 10, 15, "[[#Data],[#Totals],[Column 1]:[Column 2]]")]
    public void StructureReference(string a1, int row, int col, string r1c1)
    {
        Assert.Equal(r1c1, FormulaConverter.ToR1C1(a1, row, col));
    }

    [Theory]
    [InlineData("Table1[[#Data],[#Totals],[Column 1]:[Column 2]]", 10, 15, "Table1[[#Data],[#Totals],[Column 1]:[Column 2]]")]
    public void TableStructureReference(string a1, int row, int col, string r1c1)
    {
        Assert.Equal(r1c1, FormulaConverter.ToR1C1(a1, row, col));
    }

    [Theory]
    [InlineData("[1]!Table1[Column]", 10, 15, "[1]!Table1[Column]")]
    public void ExternalStructureReference(string a1, int row, int col, string r1c1)
    {
        Assert.Equal(r1c1, FormulaConverter.ToR1C1(a1, row, col));
    }

    [Theory]
    [InlineData(" some_name + other_name", 1, 1, " some_name + other_name")]
    public void Name(string a1, int row, int col, string r1c1)
    {
        Assert.Equal(r1c1, FormulaConverter.ToR1C1(a1, row, col));
    }

    [Theory]
    [InlineData("Sheet1!defined_name", 1, 1, "Sheet1!defined_name")]
    [InlineData("'Sheet name'!defined_name", 1, 1, "'Sheet name'!defined_name")]
    public void SheetName(string a1, int row, int col, string r1c1)
    {
        Assert.Equal(r1c1, FormulaConverter.ToR1C1(a1, row, col));
    }

    [Theory]
    [InlineData("[4]!defined_name", 1, 1, "[4]!defined_name")]
    [InlineData("[4]!\\a.b?1", 1, 1, "[4]!\\a.b?1")]
    public void ExternalName(string a1, int row, int col, string r1c1)
    {
        Assert.Equal(r1c1, FormulaConverter.ToR1C1(a1, row, col));
    }

    [Theory]
    [Trait("Issue", "73")]
    [InlineData("[4]!'EURUSD,BID'", 1, 1, "[4]!'EURUSD,BID'")]
    [InlineData("[4]!'''CB03 Govt,<CUSIP>'''", 1, 1, "[4]!'''CB03 Govt,<CUSIP>'''")]
    [InlineData("[4]!'A1'", 1, 1, "[4]!'A1'")] // Without the quotes, the text is a reference.
    [InlineData("[4]!'R1C1'", 1, 1, "[4]!'R1C1'")]
    [InlineData("[4]!'TRUE'", 1, 1, "[4]!'TRUE'")]
    [InlineData("[4]!'SomeName'", 1, 1, "[4]!'SomeName'")]
    [InlineData("[4]!'Price\u00A0USD'", 1, 1, "[4]!'Price\u00A0USD'")]
    [InlineData("[4]!'\U0001F600'", 1, 1, "[4]!'\U0001F600'")]
    [InlineData("[4]!'abc' [a]", 1, 1, "[4]!'abc' [a]")]
    [InlineData("[4]!'1'+A1", 1, 1, "[4]!'1'+RC")]
    [InlineData("[4]!R1C1", 1, 1, "[4]!'R1C1'")]
    public void ExternalNameWithQuotes(string a1, int row, int col, string r1c1)
    {
        Assert.Equal(r1c1, FormulaConverter.ToR1C1(a1, row, col));
    }

    [Theory]
    [InlineData("[0]Sheet5!name", 1, 1, "[0]Sheet5!name")]
    [InlineData("'[4]Happy sheet'!data", 1, 1, "'[4]Happy sheet'!data")]
    public void ExternalSheetName(string a1, int row, int col, string r1c1)
    {
        Assert.Equal(r1c1, FormulaConverter.ToR1C1(a1, row, col));
    }

    [Theory]
    [InlineData("+B3", 1, 1, "+R[2]C[1]")]
    [InlineData("-8", 1, 1, "-8")]
    [InlineData(" - 8 ", 1, 1, " - 8 ")]
    [InlineData("100 %", 1, 1, "100 %")]
    [InlineData("@D8", 2, 5, "@R[6]C[-1]")]
    [InlineData("D8#", 2, 5, "R[6]C[-1]#")]
    [InlineData("@Sheet1!D8", 2, 5, "@Sheet1!R[6]C[-1]")]
    [InlineData("@Sheet1:Sheet2!D8", 2, 5, "@Sheet1:Sheet2!R[6]C[-1]")]
    [InlineData("@[1]Sheet1!D8", 2, 5, "@[1]Sheet1!R[6]C[-1]")]
    [InlineData("@Sheet1!name", 2, 5, "@Sheet1!name")]
    [InlineData("\n@Sheet1!$D$8:E9", 2, 5, "\n@Sheet1!R8C4:R[7]C")]
    [InlineData(" @ SUM(D8)", 2, 5, " @ SUM(R[6]C[-1])")]
    [InlineData("@{1,2}", 2, 5, "@{1,2}")]
    [InlineData("@(D8+1)%", 2, 5, "@(R[6]C[-1]+1)%")]
    public void Unary(string a1, int row, int col, string r1c1)
    {
        Assert.Equal(r1c1, FormulaConverter.ToR1C1(a1, row, col));
        Assert.Equal(a1, FormulaConverter.ToA1(r1c1, row, col));
    }

    [Theory]
    [InlineData("5+1", 1, 1, "5+1")]
    [InlineData("5 +  1 ", 1, 1, "5 +  1 ")]
    [InlineData("B3 +  $D$8 ", 1, 1, "R[2]C[1] +  R8C4 ")]
    [InlineData("B3 /  $D$8 ", 1, 1, "R[2]C[1] /  R8C4 ")]
    public void Binary(string a1, int row, int col, string r1c1)
    {
        Assert.Equal(r1c1, FormulaConverter.ToR1C1(a1, row, col));
    }

    [Theory]
    [Trait("Issue", "54")]
    [Trait("Issue", "55")]
    [InlineData("E2:@D8", 2, 5, "RC:@R[6]C[-1]")]
    [InlineData("E2 : @ $D$8 E2,E2", 2, 5, "RC : @ R8C4 RC,RC")]
    [InlineData("E2  @D8:name", 2, 5, "RC  @R[6]C[-1]:name")]
    [InlineData(" [1]Sheet1!D8", 2, 5, " [1]Sheet1!R[6]C[-1]")]
    [InlineData("E2  [1]Sheet1!D8 ", 2, 5, "RC  [1]Sheet1!R[6]C[-1] ")]
    [InlineData("E2 [1]!name", 2, 5, "RC [1]!name")]
    [InlineData("T [1]!name+T[1]", 2, 5, "T [1]!name+T[1]")]
    public void Reference_operators(string a1, int row, int col, string r1c1)
    {
        Assert.Equal(r1c1, FormulaConverter.ToR1C1(a1, row, col));
        Assert.Equal(a1, FormulaConverter.ToA1(r1c1, row, col));
    }

    [Theory]
    [Trait("Issue", "54")]
    [InlineData(" A1", " RC")]
    [InlineData(" \n 1+A1 ", " \n 1+RC ")]
    [InlineData(" T[a]", " T[a]")]
    [InlineData(" [a]", " [a]")]
    [InlineData(" (A1)", " (RC)")]
    public void Whitespace_at_start_stays_same(string a1, string r1c1)
    {
        Assert.Equal(r1c1, FormulaConverter.ToR1C1(a1, 1, 1));
        Assert.Equal(a1, FormulaConverter.ToA1(r1c1, 1, 1));
    }

    [Theory]
    [InlineData(" ( 1 + 2 ) / 4", 1, 1, " ( 1 + 2 ) / 4")]
    [InlineData("(1+((3 + A4)))", 1, 1, "(1+((3 + R[3]C)))")]
    public void Nested(string a1, int row, int col, string r1c1)
    {
        Assert.Equal(r1c1, FormulaConverter.ToR1C1(a1, row, col));
    }

    [Theory]
    [Trait("Issue", "21")]
    [InlineData("SUM(  A1  ,B2,\nC3 ) \n", 1, 1, "SUM(  RC  ,R[1]C[1],\nR[2]C[2] ) \n")]
    [InlineData("IF(A1,SUM( B1 ),)", 1, 1, "IF(RC,SUM( RC[1] ),)")]
    [InlineData("SUM(A1,B1)\u00A0\u2003", 1, 1, "SUM(RC,RC[1])\u00A0\u2003")]
    public void Text_around_arguments_and_whitespace_at_end_stay_same(string a1, int row, int col, string r1c1)
    {
        // Only the references change. The converter copies the other text from the original formula.
        Assert.Equal(r1c1, FormulaConverter.ToR1C1(a1, row, col));
    }

    // Excel for Windows gives the result 2 for LET(c,1,c+1) and LET(r,1,r+1). The file has the names _xlpm.c and _xlpm.r. The other formulas
    // are not recorded.
    [Theory]
    [Trait("Issue", "76")]
    [InlineData("LET(c,1,c+1)", "LET(_xlpm.c,1,_xlpm.c+1)", "LET(_xlpm.c,1,_xlpm.c+1)")]
    [InlineData("LET(r,1,r+1)", "LET(_xlpm.r,1,_xlpm.r+1)", "LET(_xlpm.r,1,_xlpm.r+1)")]
    [InlineData("LET(c,A1,SUM(c:A3))", "LET(_xlpm.c,RC,SUM(_xlpm.c:R[2]C))", "LET(_xlpm.c,B2,SUM(_xlpm.c:B4))")]
    [InlineData("LAMBDA(R,C,R*C)(A1,B1)", "LAMBDA(_xlpm.R,_xlpm.C,_xlpm.R*_xlpm.C)(RC,RC[1])", "LAMBDA(_xlpm.R,_xlpm.C,_xlpm.R*_xlpm.C)(B2,C2)")]
    [InlineData("LET(rc,A1,rc+1)", "LET(_xlpm.rc,RC,_xlpm.rc+1)", "LET(_xlpm.rc,B2,_xlpm.rc+1)")]
    [InlineData("LET(R1C1,A1,R1C1+1)", "LET(_xlpm.R1C1,RC,_xlpm.R1C1+1)", "LET(_xlpm.R1C1,B2,_xlpm.R1C1+1)")]
    [InlineData("LET(c,LAMBDA(x,x),C(A1))", "LET(_xlpm.c,LAMBDA(x,x),_xlpm.C(RC))", "LET(_xlpm.c,LAMBDA(x,x),_xlpm.C(B2))")]
    [InlineData("LET(c,LAMBDA(x,x),r,1,c(r)+c(c(r)))", "LET(_xlpm.c,LAMBDA(x,x),_xlpm.r,1,_xlpm.c(_xlpm.r)+_xlpm.c(_xlpm.c(_xlpm.r)))", "LET(_xlpm.c,LAMBDA(x,x),_xlpm.r,1,_xlpm.c(_xlpm.r)+_xlpm.c(_xlpm.c(_xlpm.r)))")]
    public void Name_that_is_a_reference_in_R1C1_has_the_prefix_of_a_parameter(string a1, string r1c1, string a1InB2)
    {
        Assert.Equal(r1c1, FormulaConverter.ToR1C1(a1, 1, 1));
        Assert.Equal(a1InB2, FormulaConverter.ToA1(r1c1, 2, 2));
    }

    // The prefix of an optional parameter in a file is _xlop. The use of the parameter has the prefix _xlpm.
    [Theory]
    [Trait("Issue", "78")]
    [InlineData("LAMBDA(x,[c],c+1)", "LAMBDA(x,_xlop.c,_xlpm.c+1)")]
    [InlineData("_xlfn.LAMBDA(x,[R],[C],R+C)", "_xlfn.LAMBDA(x,_xlop.R,_xlop.C,_xlpm.R+_xlpm.C)")]
    [InlineData("lambda(x, [c] ,c+1)", "lambda(x, _xlop.c ,_xlpm.c+1)")]
    [InlineData("LAMBDA(x,[c],c(x))", "LAMBDA(x,_xlop.c,_xlpm.c(x))")]
    [InlineData("LAMBDA(c,[r1c1],c+r1c1)(1)", "LAMBDA(_xlpm.c,_xlop.r1c1,_xlpm.c+_xlpm.r1c1)(1)")]
    [InlineData("LAMBDA(x,LAMBDA([c],c+x))", "LAMBDA(x,LAMBDA(_xlop.c,_xlpm.c+x))")]
    [InlineData("IF(LOG10(1),LAMBDA(x,[c],[r],c(r(x))))", "IF(LOG10(1),LAMBDA(x,_xlop.c,_xlop.r,_xlpm.c(_xlpm.r(x))))")]
    public void Optional_parameter_that_is_a_reference_in_R1C1_has_a_prefix(string a1, string r1c1)
    {
        Assert.Equal(r1c1, FormulaConverter.ToR1C1(a1, 1, 1));
        Assert.Equal(r1c1, FormulaConverter.ToA1(r1c1, 2, 2));
    }

    [Theory]
    [Trait("Issue", "78")]
    [InlineData("LAMBDA(x,[y],y+1)")]
    [InlineData("LAMBDA(x,[c])")] // The result is a column of a table.
    [InlineData("LAMBDA(x,SUM([c],1),x)")]
    [InlineData("LAMBDA(x,_xlop.c,_xlpm.c+1)")]
    [InlineData("LAMBDA([c]:[r],1)")]
    [InlineData("LAMBDA([cost total],1)")]
    // A column of a table and a function of a user
    [InlineData("SUM([c],1)+c(1)")]
    [InlineData("LAMBDA(x,SUM([c],c(x)))(1)")]
    [InlineData("LAMBDA(x,IF([c],c(x),([c])))(1)")]
    [InlineData("SUM(Table1[c])+c(1)+LAMBDA(x,x)(1)")]
    [InlineData("LAMBDA(x,[c])(1)+c(1)")]
    [InlineData("\"LAMBDA\"&[c]&c(1)")]
    [InlineData("LAMBDA([c]:[r],c(1))")]
    [InlineData("Sheet1!LAMBDA([c],c(1))")]
    public void Other_text_in_brackets_does_not_change(string formula)
    {
        Assert.Equal(formula, FormulaConverter.ToR1C1(formula, 1, 1));
    }

    [Theory]
    [Trait("Issue", "76")]
    [InlineData("LET(_xlpm.c,1,_xlpm.c+1)")]
    [InlineData("LET(cost,1,cost+1)")]
    [InlineData("LET(rc.x,1,rc.x+1)")]
    [InlineData("LET(x,1,c(x)+r(x)+c(x))")] // Functions of a user
    public void Other_name_does_not_change(string formula)
    {
        Assert.Equal(formula, FormulaConverter.ToR1C1(formula, 1, 1));
        Assert.Equal(formula, FormulaConverter.ToA1(formula, 2, 2));
    }

    // The function of a user is not in the function that has the parameter, or it is in the value of the parameter.
    // The results of Excel are not recorded.
    [Theory]
    [Trait("Issue", "81")]
    [InlineData("LAMBDA(c,c+1)(1)+c(1)", "LAMBDA(_xlpm.c,_xlpm.c+1)(1)+c(1)")]
    [InlineData("c(1)+LAMBDA(c,c(1))(1)", "c(1)+LAMBDA(_xlpm.c,_xlpm.c(1))(1)")]
    [InlineData("LET(c,c(1),c(2))", "LET(_xlpm.c,c(1),_xlpm.c(2))")]
    [InlineData("LET(c,1,r,c(1)+r(1),c(r(2)))", "LET(_xlpm.c,1,_xlpm.r,_xlpm.c(1)+r(1),_xlpm.c(_xlpm.r(2)))")]
    [InlineData("_xlfn.LET(x,c,y,c(1),x)", "_xlfn.LET(x,_xlpm.c,y,c(1),x)")]
    [InlineData("LET(x,LAMBDA(c,c(1)),c(2))", "LET(x,LAMBDA(_xlpm.c,_xlpm.c(1)),c(2))")]
    [InlineData("LET(c,{1,2,3},SUM((c(1)),r(1)))", "LET(_xlpm.c,{1,2,3},SUM((_xlpm.c(1)),r(1)))")]
    [InlineData("LET(c,1,LET(c,c(1),c(2))+c(3))", "LET(_xlpm.c,1,LET(_xlpm.c,_xlpm.c(1),_xlpm.c(2))+_xlpm.c(3))")]
    [InlineData("LET( c , SUM( 1 , 2 ) , c( 1 ) )+ c(1)", "LET( _xlpm.c , SUM( 1 , 2 ) , _xlpm.c( 1 ) )+ c(1)")]
    [InlineData(" c(1)+LET(c,1,INDEX(A1,1)+c(1))", " c(1)+LET(_xlpm.c,1,INDEX(RC,1)+_xlpm.c(1))")]
    [InlineData("LAMBDA(x,[c],c(x))(1)+c(1)", "LAMBDA(x,_xlop.c,_xlpm.c(x))(1)+c(1)")]
    [InlineData("LET([c],1,c(1))", "LET([c],1,c(1))")] // Only LAMBDA has an optional parameter.
    [InlineData("LET(c,1,Sheet1!c(1)+c(1))", "LET(_xlpm.c,1,Sheet1!c(1)+_xlpm.c(1))")]
    public void Function_of_a_user_that_is_not_a_parameter_has_no_prefix(string a1, string r1c1)
    {
        Assert.Equal(r1c1, FormulaConverter.ToR1C1(a1, 1, 1));
    }
}
