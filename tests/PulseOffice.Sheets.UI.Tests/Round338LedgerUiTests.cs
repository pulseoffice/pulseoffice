using System.Globalization;
using PulseOffice.Foundation.Units;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Pivot;
using PulseOffice.Sheets.Styling;
using PulseOffice.Sheets.UI.Slicers;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class Round338LedgerUiTests
{
    private static (IPivotPreviewer Previewer, PivotLayoutModel Model) DatedSource()
    {
        var workbook = Workbook.CreateDefault();
        var sheet = workbook.Sheets[0];
        string[] headers = ["Date", "Region", "Qty"];
        for (var c = 0; c < 3; c++) sheet.SetValue(new CellAddress(0, c), CellValue.Text(headers[c]));
        var date = workbook.Styles.Intern(CellStyle.Default with { NumberFormatId = 14 });
        for (var r = 1; r <= 2; r++)
        {
            sheet.SetValue(new CellAddress(r, 0), CellValue.Number(46000 + r));
            sheet.SetStyle(new CellAddress(r, 0), date);
            sheet.SetValue(new CellAddress(r, 1), CellValue.Text("East"));
            sheet.SetValue(new CellAddress(r, 2), CellValue.Number(r));
        }
        var source = new RangePivotSource(sheet, new CellRange(CellAddress.First, new CellAddress(2, 2)));
        var engine = new PivotEngine(new PivotAggregator(), new PivotGrouping(), new PivotFormulas(new PulseOffice.Sheets.Engine.Parsing.FormulaParser()));
        var previewer = new SourcePivotPreviewer(engine, source, new PivotLabels("Total", "{0} total") { Culture = CultureInfo.InvariantCulture });
        return (previewer, new PivotLayoutModel(source.Headers));
    }

    [Fact]
    public void The_starter_layout_sums_the_number_column_not_the_dates()
    {
        var (previewer, model) = DatedSource();
        new PivotStarterLayout().Seed(model, previewer.IsNumeric, previewer.IsDate);

        Assert.Equal(PivotArea.Value, model.AreaOf(2));
        Assert.Equal(PivotArea.Row, model.AreaOf(1));
        Assert.NotEqual(PivotArea.Value, model.AreaOf(0));
    }

    [Fact]
    public void Ticking_a_date_field_puts_it_in_rows()
    {
        var (previewer, model) = DatedSource();
        model.Toggle(0, true, previewer.IsNumeric);

        Assert.Equal(PivotArea.Row, model.AreaOf(0));
    }

    [Fact]
    public void A_new_slicer_is_placed_beside_the_ones_already_there()
    {
        var sheet = new Worksheet("S");
        var size = new DocumentSize(Twip.FromCentimeters(4), Twip.FromCentimeters(5));
        var first = new PlacedObject
        {
            Id = "a",
            Content = new PulseOffice.Drawing.Shapes.ShapeObject { Id = "a", Shape = PulseOffice.Drawing.Shapes.ShapeKind.Rectangle },
            Anchor = new CellAddress(0, 3),
            Size = size,
        };

        var spot = new SlicerPlacement().Beside(sheet, new CellAddress(0, 3), size, [first]);

        var left = sheet.Layout.ColumnOffset(spot.Anchor.Column).Value + spot.OffsetX.Value;
        Assert.True(left >= sheet.Layout.ColumnOffset(3).Value + size.Width.Value);
    }
}
