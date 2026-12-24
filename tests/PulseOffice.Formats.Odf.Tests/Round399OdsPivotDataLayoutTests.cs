using System.IO.Compression;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Pivot;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Formats.Odf.Tests;

public sealed class Round399OdsPivotDataLayoutTests
{
    internal static Workbook TwoValues(PivotValuesAxis axis, int? position)
    {
        var workbook = Workbook.CreateDefault();
        var sheet = workbook.Sheets[0];
        string[] headers = ["Region", "Year", "Amount"];
        for (var column = 0; column < 3; column++) sheet.SetValue(new CellAddress(0, column), CellValue.Text(headers[column]));
        sheet.SetValue(new CellAddress(1, 0), CellValue.Text("North"));
        sheet.SetValue(new CellAddress(1, 1), CellValue.Number(2024));
        sheet.SetValue(new CellAddress(1, 2), CellValue.Number(3));
        workbook.Pivots.Add(new PivotDefinition
        {
            Id = "p",
            Name = "P",
            SourceSheet = sheet.Name,
            SourceRange = new CellRange(CellAddress.First, new CellAddress(1, 2)),
            DestinationSheet = sheet.Name,
            Destination = new CellAddress(0, 5),
            OutputRange = new CellRange(new CellAddress(0, 5), new CellAddress(3, 7)),
            ValuesAxis = axis,
            ValuesPosition = position,
            Fields =
            [
                new PivotField { SourceName = "Region", SourceColumnIndex = 0, Area = PivotArea.Row },
                new PivotField { SourceName = "Year", SourceColumnIndex = 1, Area = PivotArea.Row, AreaOrder = 1 },
                new PivotField { SourceName = "Amount", SourceColumnIndex = 2, Area = PivotArea.Value },
                new PivotField { SourceName = "Amount", SourceColumnIndex = 2, Area = PivotArea.Value, AreaOrder = 1, Aggregation = PivotAggregation.Count, DisplayName = "Count" },
            ],
        });
        return workbook;
    }

    private static (PivotDefinition Read, string Content) Through(Workbook workbook)
    {
        using var stream = new MemoryStream();
        new OdsWriter().Write(workbook, stream);
        stream.Position = 0;
        using var zip = new ZipArchive(new MemoryStream(stream.ToArray()));
        using var reader = new StreamReader(zip.GetEntry("content.xml")!.Open());
        var content = reader.ReadToEnd();
        return (Assert.Single(new OdsReader().Read(stream).Value!.Pivots), content);
    }

    [Fact]
    public void Two_value_fields_write_the_data_layout_field_in_columns()
    {
        var (read, content) = Through(TwoValues(PivotValuesAxis.Column, null));

        Assert.Contains("table:is-data-layout-field=\"true\" table:orientation=\"column\"", content);
        Assert.Equal(PivotValuesAxis.Column, read.ValuesAxis);
        Assert.Null(read.ValuesPosition);
    }

    [Fact]
    public void Values_in_rows_and_their_position_cross_ods()
    {
        var (read, _) = Through(TwoValues(PivotValuesAxis.Row, 1));

        Assert.Equal(PivotValuesAxis.Row, read.ValuesAxis);
        Assert.Equal(1, read.ValuesPosition);
        Assert.Equal(2, read.In(PivotArea.Value).Count());
    }
}
