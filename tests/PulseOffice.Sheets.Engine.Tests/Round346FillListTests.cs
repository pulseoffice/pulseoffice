using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.Engine.Tests;

public sealed class Round346FillListTests
{
    private sealed class OneList : IFillLists
    {
        public IReadOnlyList<IReadOnlyList<string>> Lists() => [["Low", "Medium", "High"]];
    }

    [Fact]
    public void AutoFill_continues_a_user_list()
    {
        var sheet = new Workbook().AddSheet("Data");
        sheet.SetValue(new CellAddress(0, 0), CellValue.Text("Medium"));
        var fill = new SheetFill(new PulseOffice.Sheets.Formatting.SystemSpreadsheetLocale(), new PulseOffice.Sheets.Formatting.CalendarFormats(), new OneList());

        var filled = fill.Extend(sheet, new CellRange(new CellAddress(0, 0), new CellAddress(0, 0)), new CellRange(new CellAddress(0, 0), new CellAddress(2, 0)), FillDirection.Down);

        Assert.Equal(["High", "Low"], filled.Select(item => item.Cell.Value.AsText()).ToArray());
    }
}
