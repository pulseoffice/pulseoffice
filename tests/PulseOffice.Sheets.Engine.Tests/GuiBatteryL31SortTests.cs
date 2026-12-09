using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Values;
using Xunit;
using SortKey = PulseOffice.Sheets.Engine.Operations.SortKey;

namespace PulseOffice.Sheets.Engine.Tests;

public sealed class GuiBatteryL31SortTests
{
    [Theory]
    [InlineData(false, "item10", "item2", "item9")]
    [InlineData(true, "item2", "item9", "item10")]
    public void Natural_sort_orders_numbers_inside_text_by_value(bool natural, string first, string second, string third)
    {
        var sheet = Workbook.CreateDefault().Sheets[0];
        string[] values = ["item9", "item10", "item2"];
        for (var row = 0; row < values.Length; row++) sheet.SetValue(new CellAddress(row, 0), CellValue.Text(values[row]));

        new SheetSorter().Sort(sheet, new CellRange(CellAddress.First, new CellAddress(2, 0)), [new SortKey(0) { Natural = natural }], hasHeader: false);

        Assert.Equal([first, second, third], [.. Enumerable.Range(0, 3).Select(row => sheet.GetValue(new CellAddress(row, 0)).AsText())]);
    }
}
