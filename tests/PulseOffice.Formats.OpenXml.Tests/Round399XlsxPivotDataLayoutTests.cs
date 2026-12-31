using DocumentFormat.OpenXml.Packaging;
using PulseOffice.Sheets.Pivot;
using PivotArea = PulseOffice.Sheets.Pivot.PivotArea;
using PivotField = PulseOffice.Sheets.Pivot.PivotField;
using Workbook = PulseOffice.Sheets.Workbook;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round399XlsxPivotDataLayoutTests
{
    private static Workbook TwoValues(PivotValuesAxis axis, int? position)
    {
        var workbook = Round264XlsxPivotTests.Pivoted(new PivotField { SourceName = "Amount", SourceColumnIndex = 2, Area = PivotArea.Value });
        var pivot = workbook.Pivots[0];
        workbook.Pivots[0] = pivot with
        {
            ValuesAxis = axis,
            ValuesPosition = position,
            Fields = [.. pivot.Fields, new PivotField { SourceName = "Amount", SourceColumnIndex = 2, Area = PivotArea.Value, AreaOrder = 1, Aggregation = PivotAggregation.Count, DisplayName = "Count" }],
        };
        return workbook;
    }

    [Fact]
    public void Values_in_rows_are_written_as_the_data_field_in_row_fields_and_read_back()
    {
        using var stream = new MemoryStream();
        new XlsxWriter().Write(TwoValues(PivotValuesAxis.Row, 1), stream);
        stream.Position = 0;
        using (var document = SpreadsheetDocument.Open(new MemoryStream(stream.ToArray()), false))
        {
            var definition = document.WorkbookPart!.WorksheetParts.SelectMany(part => part.PivotTableParts).Single().PivotTableDefinition!;
            Assert.Equal([0, -2, 1], definition.RowFields!.Elements<DocumentFormat.OpenXml.Spreadsheet.Field>().Select(field => field.Index!.Value));
            Assert.Null(definition.ColumnFields);
            Assert.True(definition.DataOnRows!.Value);
            Assert.Contains(definition.RowItems!.Elements<DocumentFormat.OpenXml.Spreadsheet.RowItem>(), item => item.Index?.Value == 1);
        }

        var read = Assert.Single(new XlsxReader().Read(stream).Value!.Pivots);
        Assert.Equal(PivotValuesAxis.Row, read.ValuesAxis);
        Assert.Equal(1, read.ValuesPosition);
    }

    [Fact]
    public void Values_in_columns_stay_in_columns()
    {
        using var stream = new MemoryStream();
        new XlsxWriter().Write(TwoValues(PivotValuesAxis.Column, null), stream);
        stream.Position = 0;

        var read = Assert.Single(new XlsxReader().Read(stream).Value!.Pivots);
        Assert.Equal(PivotValuesAxis.Column, read.ValuesAxis);
        Assert.Null(read.ValuesPosition);
    }
}
