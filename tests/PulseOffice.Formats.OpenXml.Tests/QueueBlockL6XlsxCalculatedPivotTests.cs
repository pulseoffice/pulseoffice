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

public sealed class QueueBlockL6XlsxCalculatedPivotTests
{
    private static Workbook Pivoted()
    {
        var workbook = Workbook.CreateDefault();
        var sheet = workbook.Sheets[0];
        sheet.SetValue(new CellAddress(0, 0), CellValue.Text("Region"));
        sheet.SetValue(new CellAddress(0, 1), CellValue.Text("Amount"));
        sheet.SetValue(new CellAddress(1, 0), CellValue.Text("North"));
        sheet.SetValue(new CellAddress(1, 1), CellValue.Number(10));
        sheet.SetValue(new CellAddress(2, 0), CellValue.Text("South"));
        sheet.SetValue(new CellAddress(2, 1), CellValue.Number(20));
        workbook.Pivots.Add(new PivotDefinition
        {
            Id = "p", Name = "P", SourceSheet = sheet.Name, SourceRange = new CellRange(CellAddress.First, new CellAddress(2, 1)),
            DestinationSheet = sheet.Name, Destination = new CellAddress(0, 4),
            Fields =
            [
                new PivotField { SourceName = "Region", SourceColumnIndex = 0, Area = PivotArea.Row },
                new PivotField { SourceName = "Double", SourceColumnIndex = -1, Area = PivotArea.Value, AreaOrder = 0, Formula = "=Amount*2" },
                new PivotField { SourceName = "Amount", SourceColumnIndex = 1, Area = PivotArea.Value, AreaOrder = 1 },
                new PivotField { SourceName = "Half", SourceColumnIndex = -1, Formula = "=Amount/2" },
            ],
        });
        return workbook;
    }

    [Fact]
    public void Calculated_fields_are_cache_formulas_and_come_back()
    {
        var workbook = Pivoted();
        var losses = new XlsxSpreadsheetWriter().CheckFidelity(workbook).Losses;
        Assert.DoesNotContain(losses, loss => loss.Code is "XLSX247" or "XLSX030");
        using var stream = new MemoryStream();
        new XlsxWriter().Write(workbook, stream);

        stream.Position = 0;
        using (var document = SpreadsheetDocument.Open(stream, false))
        {
            var table = document.WorkbookPart!.WorksheetParts.SelectMany(part => part.PivotTableParts).Single();
            var cacheFields = table.PivotTableCacheDefinitionPart!.PivotCacheDefinition!.CacheFields!.Elements<CacheField>().ToList();
            Assert.Equal(4, cacheFields.Count);
            Assert.Equal(("Double", "Amount*2", false), (cacheFields[2].Name!.Value, cacheFields[2].Formula!.Value, cacheFields[2].DatabaseField!.Value));
            Assert.Equal(4, table.PivotTableDefinition!.PivotFields!.Elements<DocumentFormat.OpenXml.Spreadsheet.PivotField>().Count());
            Assert.Equal([2u, 1u], table.PivotTableDefinition.DataFields!.Elements<DataField>().Select(data => data.Field!.Value));
        }

        stream.Position = 0;
        var read = Assert.Single(new XlsxReader().Read(stream).Value!.Pivots);
        var values = read.In(PivotArea.Value).ToList();
        Assert.Equal(("Double", "=Amount*2", -1), (values[0].SourceName, values[0].Formula, values[0].SourceColumnIndex));
        Assert.Equal(("Amount", (string?)null), (values[1].SourceName, values[1].Formula));
        var half = Assert.Single(read.Fields, field => field.SourceName == "Half");
        Assert.Equal((PivotArea.Unused, "=Amount/2"), (half.Area, half.Formula));
    }
}
