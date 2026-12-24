using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.Engine.Tests;

public class Round399ColourSortTests(EngineFixture fixture) : IClassFixture<EngineFixture>
{
    [Fact]
    public void Rows_with_the_chosen_cell_colour_go_on_top_and_keep_their_order()
    {
        var (workbook, _) = fixture.CreateWorkbook();
        var sheet = workbook.Sheets[0];
        var red = workbook.Styles.Intern(Styling.CellStyle.Default with { BackgroundHex = "#FF0000" });
        string[] names = ["a", "b", "c", "d"];
        for (var row = 0; row < names.Length; row++) sheet.SetValue(new CellAddress(row, 0), CellValue.Text(names[row]));
        sheet.SetStyle(new CellAddress(1, 0), red);
        sheet.SetStyle(new CellAddress(3, 0), red);

        new SheetSorter(new PulseOffice.Sheets.Formatting.SystemSpreadsheetLocale(), new SortAppearance(null))
            .Sort(sheet, new CellRange(CellAddress.First, new CellAddress(3, 0)), [new SortKey(0) { Mark = new SortMark(SortBasis.CellColor, "#FF0000") }]);

        Assert.Equal(["b", "d", "a", "c"], Enumerable.Range(0, 4).Select(row => sheet.GetValue(new CellAddress(row, 0)).AsText()));
    }
}
