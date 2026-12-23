using System.IO.Compression;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using PulseOffice.Charts;
using PulseOffice.Formats.Odf;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Pivot;
using CellValue = PulseOffice.Sheets.Values.CellValue;
using PivotArea = PulseOffice.Sheets.Pivot.PivotArea;
using PivotField = PulseOffice.Sheets.Pivot.PivotField;
using Workbook = PulseOffice.Sheets.Workbook;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round370LedgerXlsxTests
{
    private static Workbook Pivoted()
    {
        var workbook = Workbook.CreateDefault();
        var sheet = workbook.Sheets[0];
        sheet.SetValue(new CellAddress(0, 0), CellValue.Text("Region"));
        sheet.SetValue(new CellAddress(0, 1), CellValue.Text("Qty"));
        sheet.SetValue(new CellAddress(1, 0), CellValue.Text("North"));
        sheet.SetValue(new CellAddress(1, 1), CellValue.Number(10));
        workbook.Pivots.Add(new PivotDefinition
        {
            Id = "p", Name = "P", SourceSheet = sheet.Name, SourceRange = new CellRange(CellAddress.First, new CellAddress(1, 1)),
            DestinationSheet = sheet.Name, Destination = new CellAddress(0, 4),
            ShownValueCaptions = ["Summe von Qty", "Umsatz"], ShownValuesCaption = "Werte",
            Fields =
            [
                new PivotField { SourceName = "Region", SourceColumnIndex = 0, Area = PivotArea.Row },
                new PivotField { SourceName = "Qty", SourceColumnIndex = 1, Area = PivotArea.Value, AreaOrder = 0 },
                new PivotField { SourceName = "Umsatz", SourceColumnIndex = -1, Area = PivotArea.Value, AreaOrder = 1, Formula = "=Qty*2" },
            ],
        });
        return workbook;
    }

    [Fact]
    public void Pivot_data_fields_carry_the_captions_the_sheet_shows()
    {
        using var stream = new MemoryStream();
        new XlsxWriter().Write(Pivoted(), stream);

        stream.Position = 0;
        using (var document = SpreadsheetDocument.Open(stream, false))
        {
            var table = document.WorkbookPart!.WorksheetParts.SelectMany(part => part.PivotTableParts).Single().PivotTableDefinition!;
            Assert.Equal("Werte", table.DataCaption!.Value);
            Assert.Equal(["Summe von Qty", "Umsatz "], table.DataFields!.Elements<DataField>().Select(data => data.Name!.Value));
        }

        stream.Position = 0;
        var read = Assert.Single(new XlsxReader().Read(stream).Value!.Pivots).In(PivotArea.Value).ToList();
        Assert.Null(read[1].DisplayName);
    }

    [Fact]
    public void A_trendline_is_written_dashed_in_its_series_colour()
    {
        var workbook = new Workbook();
        var sheet = workbook.AddSheet("Dati");
        sheet.SetValue(new CellAddress(0, 0), CellValue.Text("M"));
        sheet.SetValue(new CellAddress(0, 1), CellValue.Text("V"));
        sheet.SetValue(new CellAddress(1, 0), CellValue.Text("a"));
        sheet.SetValue(new CellAddress(1, 1), CellValue.Number(1));
        sheet.SetValue(new CellAddress(2, 0), CellValue.Text("b"));
        sheet.SetValue(new CellAddress(2, 1), CellValue.Number(3));
        var chart = new ChartDefinition { Id = "c", Type = ChartType.Column, SourceSheet = "Dati", SourceRange = "A1:B3" }
            .WithSeriesFormat(0, new ChartSeriesFormat { Trendline = new ChartTrendline(TrendlineKind.Linear) });
        sheet.Objects.Add(new PulseOffice.Sheets.PlacedObject { Id = "c", Content = chart, Anchor = new CellAddress(1, 4) });

        using var xlsx = new MemoryStream();
        new XlsxWriter().Write(workbook, xlsx);
        xlsx.Position = 0;
        using (var archive = new ZipArchive(xlsx, ZipArchiveMode.Read, true))
        {
            var xml = new StreamReader(archive.Entries.Single(entry => entry.FullName.Contains("charts/chart")).Open()).ReadToEnd();
            var trend = xml[xml.IndexOf("<c:trendline", StringComparison.Ordinal)..xml.IndexOf("</c:trendline>", StringComparison.Ordinal)];
            Assert.Contains("prstDash val=\"dash\"", trend, StringComparison.Ordinal);
            Assert.Contains("solidFill", trend, StringComparison.Ordinal);
        }

        using var ods = new MemoryStream();
        new OdsWriter().Write(workbook, ods);
        ods.Position = 0;
        using var odsArchive = new ZipArchive(ods, ZipArchiveMode.Read);
        var content = string.Concat(odsArchive.Entries.Where(entry => entry.FullName.EndsWith("content.xml", StringComparison.Ordinal) && entry.FullName.Contains('/'))
            .Select(entry => new StreamReader(entry.Open()).ReadToEnd()));
        Assert.Contains("-trend\" style:family=\"chart\"", content, StringComparison.Ordinal);
        Assert.Contains("svg:stroke-color", content[content.IndexOf("-trend\" style:family", StringComparison.Ordinal)..], StringComparison.Ordinal);
    }
}
