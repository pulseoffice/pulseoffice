using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Pivot;
using CellValue = PulseOffice.Sheets.Values.CellValue;
using PivotArea = PulseOffice.Sheets.Pivot.PivotArea;
using PivotField = PulseOffice.Sheets.Pivot.PivotField;
using Workbook = PulseOffice.Sheets.Workbook;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class QueueBlockL2XlsxPivotTests
{
    private static Workbook Pivoted()
    {
        var workbook = Workbook.CreateDefault();
        var sheet = workbook.Sheets[0];
        string[][] rows = [["Region", "City", "Amount"], ["North", "Oslo", "10"], ["North", "Bergen", "30"], ["South", "Rome", "20"], ["West", "Lima", "5"]];
        for (var r = 0; r < rows.Length; r++)
            for (var c = 0; c < 3; c++)
                sheet.SetValue(new CellAddress(r, c), r > 0 && c == 2 ? CellValue.Number(double.Parse(rows[r][c], System.Globalization.CultureInfo.InvariantCulture)) : CellValue.Text(rows[r][c]));

        var engine = new PivotEngine(new PivotAggregator(), new PivotGrouping(), new PivotFormulas(new PulseOffice.Sheets.Engine.Parsing.FormulaParser()));
        Assert.True(new PivotCoordinator(engine, new PivotRenderer()).Apply(workbook, new PivotDefinition
        {
            Id = "p", Name = "P", SourceSheet = sheet.Name, SourceRange = new CellRange(CellAddress.First, new CellAddress(4, 2)),
            DestinationSheet = "Out", Destination = CellAddress.First, InsertBlankRows = true,
            Fields =
            [
                new PivotField { SourceName = "City", SourceColumnIndex = 1, Area = PivotArea.Filter },
                new PivotField
                {
                    SourceName = "Region", SourceColumnIndex = 0, Area = PivotArea.Row,
                    ManualGroups = [new PivotItemGroup("Cold", ["North", "West"])],
                    LabelFilter = new PivotLabelFilter(PivotLabelFilterKind.Contains, "o"),
                    ValueFilter = new PivotValueFilter(PivotValueFilterKind.GreaterThan, 0, 1),
                },
                new PivotField { SourceName = "Amount", SourceColumnIndex = 2, Area = PivotArea.Value },
            ],
        }, new PivotLabels("Grand total", "{0} total")).Succeeded);
        return workbook;
    }

    [Fact]
    public void Page_fields_groups_filters_blank_lines_and_row_items_cross_xlsx()
    {
        var workbook = Pivoted();
        Assert.DoesNotContain(new XlsxSpreadsheetWriter().CheckFidelity(workbook).Losses, loss => loss.Code == "XLSX030");
        using var stream = new MemoryStream();
        new XlsxWriter().Write(workbook, stream);

        stream.Position = 0;
        using (var document = SpreadsheetDocument.Open(stream, false))
        {
            var table = document.WorkbookPart!.WorksheetParts.SelectMany(part => part.PivotTableParts).Single().PivotTableDefinition!;
            Assert.Equal("A3:B6", table.Location!.Reference!.Value);
            Assert.Equal(1u, table.Location.RowPageCount!.Value);
            Assert.Equal(3u, table.RowItems!.Count!.Value);
            Assert.Equal(ItemValues.Grand, table.RowItems.Elements<RowItem>().Last().ItemType!.Value);
            Assert.Equal(2, table.GetFirstChild<PivotFilters>()!.Elements<PivotFilter>().Count());
        }

        stream.Position = 0;
        var read = Assert.Single(new XlsxReader().Read(stream).Value!.Pivots);
        Assert.Equal(CellAddress.First, read.Destination);
        Assert.True(read.InsertBlankRows);
        var region = Assert.Single(read.In(PivotArea.Row));
        Assert.Equal(("Region", 0), (region.SourceName, region.SourceColumnIndex));
        var group = Assert.Single(region.ManualGroups);
        Assert.Equal("Cold", group.Name);
        Assert.Equal(["North", "West"], group.Items);
        Assert.Equal(new PivotLabelFilter(PivotLabelFilterKind.Contains, "o"), region.LabelFilter);
        Assert.Equal(new PivotValueFilter(PivotValueFilterKind.GreaterThan, 0, 1), region.ValueFilter);
    }
}
