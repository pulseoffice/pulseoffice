using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.Engine.Tests;

public class Round354RowKeyTests
{
    [Fact]
    public void Rows_whose_joined_cells_coincide_are_not_duplicates()
    {
        var sheet = new Worksheet("Big");
        sheet.SetValue(new CellAddress(0, 0), CellValue.Text("209"));
        sheet.SetValue(new CellAddress(0, 1), CellValue.Text("990"));
        sheet.SetValue(new CellAddress(1, 0), CellValue.Text("2099"));
        sheet.SetValue(new CellAddress(1, 1), CellValue.Text("90"));

        var plan = new DuplicateRemover(new SelectionWorkArea()).Plan(
            sheet, new DuplicateRemovalRequest(new CellRange(new CellAddress(0, 0), new CellAddress(1, 1)), HasHeader: false));

        Assert.Empty(plan.RowsToRemove);
    }

    [Fact]
    public void Filter_row_keys_compare_cell_by_cell()
    {
        var sheet = new Worksheet("Data");
        sheet.SetValue(new CellAddress(0, 0), CellValue.Text("at"));
        sheet.SetValue(new CellAddress(0, 1), CellValue.Text("b"));
        sheet.SetValue(new CellAddress(1, 0), CellValue.Text("a"));
        sheet.SetValue(new CellAddress(1, 1), CellValue.Text("tb"));
        sheet.SetValue(new CellAddress(2, 0), CellValue.Text("AT"));
        sheet.SetValue(new CellAddress(2, 1), CellValue.Text("B"));
        var keys = new FilterRowKey();
        var seen = keys.Distinct(caseSensitive: false);

        Assert.True(seen.Add(keys.Key(sheet, 0, 0, 2)));
        Assert.True(seen.Add(keys.Key(sheet, 1, 0, 2)));
        Assert.False(seen.Add(keys.Key(sheet, 2, 0, 2)));
    }
}
