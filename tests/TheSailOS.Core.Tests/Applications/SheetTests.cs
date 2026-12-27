using TheSailOS.Core.Applications.Sheets;

namespace TheSailOS.Core.Tests.Applications;

public sealed class SheetTests
{
    private readonly Sheet _sheet = new();

    [Theory]
    [InlineData("=1+2*3", "7")]
    [InlineData("=(1+2)*3", "9")]
    [InlineData("=2^3^2", "512")]
    [InlineData("=-2^2", "-4")]
    [InlineData("=10-2-3", "5")]
    [InlineData("=50%", "0.5")]
    [InlineData("=200*10%", "20")]
    [InlineData("=0.1+0.2", "0.3")]
    [InlineData("=\"a\"&\"b \"\"c\"\"\"", "ab \"c\"")]
    [InlineData("=1&2", "12")]
    [InlineData("=1<2", "TRUE")]
    [InlineData("=\"Anna\"=\"anna\"", "TRUE")]
    [InlineData("=1<>1", "FALSE")]
    [InlineData("=IF(2>1;\"yes\";\"no\")", "yes")]
    [InlineData("=if(false, 1/0, 5)", "5")]
    [InlineData("=ROUND(2.345, 2)", "2.35")]
    [InlineData("=ROUND(1234, -2)", "1200")]
    [InlineData("=MOD(-1, 3)", "2")]
    [InlineData("=LEFT(\"harbour\", 4)&RIGHT(\"sail\")", "harbl")]
    [InlineData("=PI()-PI", "0")]
    [InlineData("=AND(TRUE, 1, 2>1)", "TRUE")]
    [InlineData("=MEDIAN(5, 1, 3, 100)", "4")]
    [InlineData("=1/0", "#DIV/0")]
    [InlineData("=MOD(1,0)", "#DIV/0")]
    [InlineData("=SQRT(-1)", "#NUM")]
    [InlineData("=\"a\"+1", "#VALUE")]
    [InlineData("=HELLO(1)", "#NAME")]
    [InlineData("=hello", "#NAME")]
    [InlineData("=1+", "#SYNTAX")]
    [InlineData("=(1", "#SYNTAX")]
    [InlineData("=A1:A2", "#SYNTAX")]
    [InlineData("=ABS()", "#SYNTAX")]
    [InlineData("=ZZ1", "#REF")]
    [InlineData("=A1000", "#REF")]
    [InlineData("=~", "#SYNTAX")]
    [InlineData("=\"open", "#SYNTAX")]
    [InlineData("3,5", "3.5")]
    [InlineData("12%", "0.12")]
    [InlineData("'007", "007")]
    [InlineData("hello", "hello")]
    [InlineData("=", "=")]
    public void GetValue_OneCell_ShowsTheResult(string text, string expected)
    {
        _sheet.SetText(At("C3"), text);

        Assert.Equal(expected, _sheet.GetValue(At("C3")).Text);
    }

    [Fact]
    public void SetText_NeededCell_CalculatesAllThatDependOnIt()
    {
        Set("A1", "2", "A2", "3", "A3", "=SUM(A1:A2)", "B1", "=A3*10", "B2", "=B1&\" knots\"");
        Assert.Equal("50 knots", Value("B2"));

        Set("A1", "7");

        Assert.Equal("100 knots", Value("B2"));
    }

    [Fact]
    public void Functions_OverRanges_LeaveTextsOut()
    {
        Set("A1", "Miles", "A2", "10", "A3", "20", "A5", "30", "B1", "x", "B2", "1", "B3", "2");

        Set("D1", "=SUM(A1:A9)", "D2", "=AVERAGE(A1:A9)", "D3", "=COUNT(A1:A9)", "D4", "=COUNTA(A1:A9)", "D5", "=MAX(A1:B9)", "D6", "=MIN(A1:B9)");
        Set("E1", "=COUNTIF(A1:A9, \">=20\")", "E2", "=SUMIF(A1:A9, \"<25\")", "E3", "=COUNTIF(A1:A9, \"miles\")", "E4", "=AVERAGE(F1:F9)");

        Assert.Equal("60 20 3 4 30 1", string.Join(' ', "D1 D2 D3 D4 D5 D6".Split(' ').Select(Value)));
        Assert.Equal("2 30 1 #DIV/0", string.Join(' ', "E1 E2 E3 E4".Split(' ').Select(Value)));
    }

    [Fact]
    public void Errors_GoOnToWhatNeedsThem()
    {
        Set("A1", "=1/0", "A2", "=A1+1", "A3", "=SUM(A1:A2)", "A4", "=COUNT(A1:A3)");

        Assert.Equal("#DIV/0 #DIV/0 0", string.Join(' ', Value("A2"), Value("A3"), Value("A4")));
    }

    [Fact]
    public void Cycle_IsNoticedAndEndsWhenItIsBroken()
    {
        Set("A1", "=B1+1", "B1", "=C1", "C1", "=A1", "D1", "=A1", "E1", "=E1", "F1", "5");

        Assert.Equal("#CYCLE #CYCLE #CYCLE #CYCLE #CYCLE 5", string.Join(' ', "A1 B1 C1 D1 E1 F1".Split(' ').Select(Value)));

        Set("C1", "1");
        Assert.Equal("2 1 1 2", string.Join(' ', "A1 B1 C1 D1".Split(' ').Select(Value)));
    }

    /// <summary>A stack of the kernel is small, so neither a long column nor a deep formula may need a deep recursion.</summary>
    [Fact]
    public void Calculate_LongChains_NeedNoStack()
    {
        var thread = new Thread(
            () =>
            {
                _sheet.SetTexts(Enumerable.Range(1, Sheet.RowCount - 1).Select(row => (new CellAddress(0, row), $"=A{row}+1")).Reverse());
                Set("A1", "1", "B1", "=" + string.Join('+', Enumerable.Repeat("1", 900)), "B2", "=" + new string('(', 500) + "1" + new string(')', 500));
            },
            maxStackSize: 256 * 1024);
        thread.Start();
        thread.Join();

        Assert.Equal("999", Value("A999"));
        Assert.Equal("900", Value("B1"));
        Assert.Equal("#SYNTAX", Value("B2"));
    }

    [Fact]
    public void Copy_Formula_MeansTheCellsAtTheSameDistance()
    {
        Set("A1", "1", "A2", "2", "B1", "=A1*$A$1+A$2+$A1");

        _sheet.Copy(new CellRange(At("B1"), At("B1")), At("C2"));

        Assert.Equal("=B2*$A$1+B$2+$A2", _sheet.GetText(At("C2")));
        _sheet.Copy(new CellRange(At("B1"), At("B1")), At("A5"));
        Assert.Equal("=#REF*$A$1+#REF+$A5", _sheet.GetText(At("A5")));
        Assert.True(_sheet.GetValue(At("A5")).IsError);
    }

    [Fact]
    public void Fill_Down_RepeatsTheFirstRow()
    {
        Set("A1", "1", "A2", "2", "A3", "3", "B1", "=A1*2");

        _sheet.Fill(new CellRange(At("B1"), At("B3")));

        Assert.Equal("2 4 6", string.Join(' ', Value("B1"), Value("B2"), Value("B3")));
    }

    [Fact]
    public void Sort_Rows_KeepsThemTogether()
    {
        Set("A1", "pear", "B1", "1", "A2", "10", "B2", "=A2*2", "A3", "9", "B3", "3", "A5", "apple", "B5", "5");
        var range = new CellRange(At("A1"), At("B5"));

        _sheet.Sort(range, isDescending: false);
        Assert.Equal("9 10 apple pear ", string.Join(' ', "A1 A2 A3 A4 A5".Split(' ').Select(Value)));
        Assert.Equal("3 20 5 1 ", string.Join(' ', "B1 B2 B3 B4 B5".Split(' ').Select(Value)));

        _sheet.Sort(range, isDescending: true);
        Assert.Equal("pear apple 10 9 ", string.Join(' ', "A1 A2 A3 A4 A5".Split(' ').Select(Value)));
    }

    [Fact]
    public void Undo_SeveralSteps_BringsEachBack()
    {
        Set("A1", "1");
        Set("A1", "2", "A2", "3");
        _sheet.Clear(new CellRange(At("A1"), At("Z99")));

        _sheet.Undo();
        Assert.Equal("2 3", $"{Value("A1")} {Value("A2")}");
        _sheet.Undo();
        Assert.Equal("1 ", $"{Value("A1")} {Value("A2")}");
        _sheet.Redo();
        Assert.Equal("2 3", $"{Value("A1")} {Value("A2")}");
        Set("B1", "x");
        Assert.False(_sheet.CanRedo);
    }

    [Theory]
    [InlineData("a,b\nc,d\n", "a|b/c|d")]
    [InlineData("a;b\r\n\"x;y\";\"say \"\"hi\"\"\"", "a|b/x;y|say \"hi\"")]
    [InlineData("1\t2\n\t3", "1|2/|3")]
    [InlineData("\"two\nlines\",b", "two\nlines|b")]
    [InlineData("", "")]
    public void CsvParse_Texts_FindsTheFields(string text, string expected) =>
        Assert.Equal(expected, string.Join('/', CsvText.Parse(text).Select(row => string.Join('|', row))));

    [Fact]
    public void Csv_SheetWithFormulas_ComesBackTheSame()
    {
        Set("A1", "a, \"b\"", "B2", "=SUM(C1:C3)", "C1", "two\nlines", "C3", "4");

        var again = new Sheet(CsvText.Parse(CsvText.Format(_sheet.ToRows())));

        Assert.Equal(_sheet.ToRows(), again.ToRows());
        Assert.Equal("4", again.GetValue(At("B2")).Text);
        Assert.False(again.IsChanged);
    }

    [Fact]
    public void Constructor_TooManyRows_IsRefused() =>
        Assert.Throws<InvalidDataException>(() => new Sheet([.. Enumerable.Repeat<IReadOnlyList<string>>(["x"], 1000)]));

    [Theory]
    [InlineData("A1", 0, 0)]
    [InlineData("z9", 25, 8)]
    [InlineData("AA10", 26, 9)]
    [InlineData("$AZ$999", 51, 998)]
    public void CellAddress_Parse_AndBack(string text, int column, int row)
    {
        Assert.True(CellAddress.TryParse(text, out CellAddress address));
        Assert.Equal(new CellAddress(column, row), address);
        Assert.Equal(text.Replace("$", "", StringComparison.Ordinal).ToUpperInvariant(), address.ToString());
    }

    private static CellAddress At(string name) => CellAddress.TryParse(name, out CellAddress address) ? address : throw new ArgumentException(name);

    private string Value(string name) => _sheet.GetValue(At(name)).Text;

    private void Set(params string[] cellsAndTexts) =>
        _sheet.SetTexts(cellsAndTexts.Chunk(2).Select(pair => (At(pair[0]), pair[1])));
}
