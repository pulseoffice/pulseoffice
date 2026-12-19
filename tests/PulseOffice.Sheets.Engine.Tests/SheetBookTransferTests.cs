using PulseOffice.Foundation.Units;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Styling;
using PulseOffice.Sheets.Values;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Formatting;
using Xunit;

namespace PulseOffice.Sheets.Engine.Tests;

public sealed class SheetBookTransferTests
{
    [Fact]
    public void A_sheet_copied_to_another_book_keeps_cells_styles_widths_and_merges()
    {
        var source = Workbook.CreateDefault();
        var sheet = source.Sheets[0];
        sheet.SetValue(new CellAddress(0, 0), CellValue.Text("a"));
        sheet.SetStyle(new CellAddress(0, 0), source.Styles.Intern(CellStyle.Default with { BackgroundHex = "#FF0000" }));
        sheet.Layout.SetColumnWidth(0, Twip.FromPoints(120));
        sheet.Merges.Add(new CellRange(new CellAddress(0, 0), new CellAddress(0, 1)));
        sheet.TabColorHex = "#00FF00";
        var target = Workbook.CreateDefault();

        sheet.Comments[new CellAddress(2, 2)] = new CellComment { Text = "note" };
        sheet.SetFormula(new CellAddress(3, 0), "=Other.A1");
        source.AddSheet("Other");
        source.DefineName(new DefinedName("Local", $"{sheet.Name}.$A$1", sheet.Name));

        var copy = new SheetBookTransfer().Copy(source, sheet, target, "Moved", 0, "/tmp/book.ods");

        Assert.Same(copy, target.Sheets[0]);
        Assert.Equal("a", copy[new CellAddress(0, 0)].Value.AsText());
        Assert.Equal("#FF0000", target.Styles.Get(copy.StyleIdAt(new CellAddress(0, 0))).BackgroundHex);
        Assert.Equal(Twip.FromPoints(120), copy.Layout.ColumnWidth(0));
        Assert.Single(copy.Merges.All);
        Assert.Equal("#00FF00", copy.TabColorHex);
        Assert.Equal("note", copy.Comments[new CellAddress(2, 2)].Text);
        Assert.Contains("file:///tmp/book.ods", copy[new CellAddress(3, 0)].Formula);
        Assert.Contains(target.DefinedNames, name => name.Name == "Local" && name.Scope == "Moved" && name.Expression.Contains("Moved"));
    }
}
