using PulseOffice.Formats.Odf;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Pivot;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Formats.Odf.Tests;

public sealed class QueueBlockL2OdsPivotTests
{
    [Fact]
    public void Groups_label_and_value_filters_and_blank_lines_cross_ods()
    {
        var workbook = Workbook.CreateDefault();
        var sheet = workbook.Sheets[0];
        sheet.SetValue(new CellAddress(0, 0), CellValue.Text("Region"));
        sheet.SetValue(new CellAddress(0, 1), CellValue.Text("Amount"));
        sheet.SetValue(new CellAddress(1, 0), CellValue.Text("North"));
        sheet.SetValue(new CellAddress(1, 1), CellValue.Number(4));
        workbook.Pivots.Add(new PivotDefinition
        {
            Id = "p", Name = "Summary", SourceSheet = sheet.Name, SourceRange = new CellRange(CellAddress.First, new CellAddress(1, 1)),
            DestinationSheet = sheet.Name, Destination = new CellAddress(0, 4), OutputRange = new CellRange(new CellAddress(0, 4), new CellAddress(2, 5)),
            InsertBlankRows = true,
            Fields =
            [
                new PivotField
                {
                    SourceName = "Region", SourceColumnIndex = 0, Area = PivotArea.Row,
                    ManualGroups = [new PivotItemGroup("Cold", ["North", "West"])],
                    LabelFilter = new PivotLabelFilter(PivotLabelFilterKind.Between, "a", "m"),
                    ValueFilter = new PivotValueFilter(PivotValueFilterKind.LessThanOrEqual, 0, 3.5),
                },
                new PivotField { SourceName = "Amount", SourceColumnIndex = 1, Area = PivotArea.Value },
            ],
        });

        using var stream = new MemoryStream();
        new OdsWriter().Write(workbook, stream);
        stream.Position = 0;
        var read = Assert.Single(new OdsReader().Read(stream).Value!.Pivots);

        Assert.True(read.InsertBlankRows);
        var region = Assert.Single(read.In(PivotArea.Row));
        var group = Assert.Single(region.ManualGroups);
        Assert.Equal("Cold", group.Name);
        Assert.Contains("West", group.Items);
        Assert.Equal(new PivotLabelFilter(PivotLabelFilterKind.Between, "a", "m"), region.LabelFilter);
        Assert.Equal(new PivotValueFilter(PivotValueFilterKind.LessThanOrEqual, 0, 3.5), region.ValueFilter);
    }
}
