using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.Engine.Tests;

public sealed class SheetAutoSumTests
{
    private readonly SheetAutoSum _autoSum = new();

    private static Worksheet Sheet(params (int Row, int Column)[] numbers)
    {
        var sheet = new Worksheet("S");
        foreach (var (row, column) in numbers) sheet.SetValue(new CellAddress(row, column), CellValue.Number(1));
        return sheet;
    }

    [Fact]
    public void A_single_cell_sums_the_numbers_above_then_those_on_the_left()
    {
        var sheet = Sheet((0, 0), (1, 0), (2, 0), (5, 0), (5, 1));

        Assert.Equal("=SUM(A1:A3)", Assert.Single(_autoSum.Plan(sheet, CellRange.Single(new CellAddress(3, 0)))).Formula);
        Assert.Equal("=SUM(A6:B6)", Assert.Single(_autoSum.Plan(sheet, CellRange.Single(new CellAddress(5, 2)))).Formula);
        Assert.Empty(_autoSum.Plan(sheet, CellRange.Single(new CellAddress(9, 9))));
    }

    [Fact]
    public void A_range_gets_one_sum_below_each_column_holding_numbers()
    {
        var sheet = Sheet((0, 0), (1, 0), (1, 2));
        var plan = _autoSum.Plan(sheet, new CellRange(new CellAddress(0, 0), new CellAddress(1, 2)));

        Assert.Equal([new CellAddress(2, 0), new CellAddress(2, 2)], plan.Select(p => p.Target));
        Assert.Equal("=SUM(C1:C2)", plan[1].Formula);
    }
}
