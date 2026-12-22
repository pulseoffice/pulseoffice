using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Pivot;
using PulseOffice.Sheets.Styling;
using PulseOffice.Sheets.Values;
using Xunit;
using Workbook = PulseOffice.Sheets.Workbook;
using CellValue = PulseOffice.Sheets.Values.CellValue;
using CellStyle = PulseOffice.Sheets.Styling.CellStyle;
using PivotField = PulseOffice.Sheets.Pivot.PivotField;
using PivotArea = PulseOffice.Sheets.Pivot.PivotArea;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round338XlsxTests
{
    [Fact]
    public void The_active_sheet_survives_a_round_trip()
    {
        var workbook = new Workbook();
        workbook.AddSheet("Data");
        workbook.ActiveSheet = workbook.AddSheet("Pivot1");

        using var xlsx = new MemoryStream();
        new XlsxWriter().Write(workbook, xlsx);
        xlsx.Position = 0;
        var back = new XlsxReader().Read(xlsx).Value!;

        Assert.Equal("Pivot1", back.ActiveSheet?.Name);
    }

    [Fact]
    public void A_date_column_filtered_by_a_period_is_a_date_cache_field_with_iso_bounds()
    {
        var workbook = Workbook.CreateDefault();
        var sheet = workbook.Sheets[0];
        sheet.SetValue(new CellAddress(0, 0), CellValue.Text("Region"));
        sheet.SetValue(new CellAddress(0, 1), CellValue.Text("Date"));
        sheet.SetValue(new CellAddress(0, 2), CellValue.Text("Qty"));
        var date = workbook.Styles.Intern(CellStyle.Default with { NumberFormatId = 14 });
        for (var row = 1; row <= 2; row++)
        {
            sheet.SetValue(new CellAddress(row, 0), CellValue.Text("East"));
            sheet.SetValue(new CellAddress(row, 1), CellValue.Number(46000 + row));
            sheet.SetStyle(new CellAddress(row, 1), date);
            sheet.SetValue(new CellAddress(row, 2), CellValue.Number(row));
        }
        workbook.Pivots.Add(new PivotDefinition
        {
            Id = "p", Name = "P", SourceSheet = sheet.Name, SourceRange = new CellRange(CellAddress.First, new CellAddress(2, 2)),
            DestinationSheet = sheet.Name, Destination = new CellAddress(0, 5),
            OutputRange = new CellRange(new CellAddress(0, 5), new CellAddress(2, 6)),
            DateRanges = [new PivotDateRange("Date", new DateOnly(2025, 12, 1), new DateOnly(2026, 1, 31))],
            Fields =
            [
                new PivotField { SourceName = "Region", SourceColumnIndex = 0, Area = PivotArea.Row },
                new PivotField { SourceName = "Qty", SourceColumnIndex = 2, Area = PivotArea.Value },
            ],
        });

        using var stream = new MemoryStream();
        new XlsxWriter().Write(workbook, stream);
        stream.Position = 0;
        using var document = SpreadsheetDocument.Open(stream, false);
        var cache = document.WorkbookPart!.PivotTableCacheDefinitionParts.Single().PivotCacheDefinition!;
        var dateField = cache.CacheFields!.Elements<CacheField>().Single(field => field.Name == "Date");
        var filter = document.WorkbookPart.WorksheetParts.SelectMany(part => part.PivotTableParts).Single()
            .PivotTableDefinition!.Descendants<PivotFilter>().Single();

        Assert.True(dateField.SharedItems!.ContainsDate?.Value);
        Assert.Equal("2025-12-01T00:00:00", filter.StringValue1?.Value);
    }
}
