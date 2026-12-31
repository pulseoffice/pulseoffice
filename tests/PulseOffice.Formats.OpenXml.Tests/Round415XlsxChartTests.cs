using System.IO.Compression;
using PulseOffice.Charts;
using PulseOffice.Drawing;
using PulseOffice.Foundation.Units;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round415XlsxChartTests
{
    private static Workbook Book(ChartDefinition chart)
    {
        var workbook = Workbook.CreateDefault();
        var sheet = workbook.Sheets[0];
        string[] headers = ["", "Bars", "Dots", "X"];
        for (var column = 0; column < 4; column++) sheet[new CellAddress(0, column)] = new Cell { Value = CellValue.Text(headers[column]) };
        var euro = workbook.Styles.Intern(workbook.Styles.Get(0) with { NumberFormatId = workbook.NumberFormats.Register("#,##0.00 \"€\"") });
        for (var row = 1; row < 4; row++)
        {
            sheet[new CellAddress(row, 0)] = new Cell { Value = CellValue.Text("c" + row) };
            sheet[new CellAddress(row, 1)] = new Cell { Value = CellValue.Number(row * 10), StyleId = euro };
            sheet[new CellAddress(row, 2)] = new Cell { Value = CellValue.Number(row) };
            sheet[new CellAddress(row, 3)] = new Cell { Value = CellValue.Number(row + 0.5) };
        }
        sheet.Objects.Add(new PlacedObject { Id = "chart", Content = chart with { SourceSheet = sheet.Name }, Anchor = new CellAddress(5, 0), Size = new DocumentSize(Twip.FromCentimeters(10), Twip.FromCentimeters(6)) });
        return workbook;
    }

    private static ChartDefinition Mixed(string sheet) => new()
    {
        Id = "chart", Type = ChartType.ColumnLine, SourceSheet = sheet, SourceRange = "A1:C4",
        SeriesTypes = [ChartType.Column, ChartType.ScatterWithLines],
        SeriesSources = [new($"{sheet}!B1", $"{sheet}!B2:B4", $"{sheet}!A2:A4"), new($"{sheet}!C1", $"{sheet}!C2:C4", $"{sheet}!D2:D4")],
    };

    private static byte[] Written(Workbook workbook)
    {
        using var stream = new MemoryStream();
        new XlsxWriter().Write(workbook, stream);
        return stream.ToArray();
    }

    private static ChartDefinition Chart(Workbook workbook) => (ChartDefinition)workbook.Sheets[0].Objects.Single().Content;

    private static byte[] Edited(byte[] file, Func<string, string> edit)
    {
        using var stream = new MemoryStream();
        stream.Write(file);
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Update, true))
        {
            var entry = archive.Entries.Single(part => part.FullName.Contains("/charts/chart", StringComparison.Ordinal) && part.FullName.EndsWith(".xml", StringComparison.Ordinal));
            string text;
            using (var reader = new StreamReader(entry.Open())) text = reader.ReadToEnd();
            var name = entry.FullName;
            entry.Delete();
            using var writer = new StreamWriter(archive.CreateEntry(name).Open());
            writer.Write(edit(text));
        }
        return stream.ToArray();
    }

    [Fact]
    public void Columns_and_scatter_keep_both_series_and_their_positions()
    {
        var name = Workbook.CreateDefault().Sheets[0].Name;
        var written = Written(Book(Mixed(name)));

        var workbook = new XlsxReader().Read(new MemoryStream(written)).Value!;
        var chart = Chart(workbook);

        Assert.Equal(ChartType.ColumnLine, chart.Type);
        Assert.Equal([ChartType.Column, ChartType.ScatterWithLines], chart.SeriesTypes);
        Assert.Equal(0, chart.LeftOutSeries);
        var data = new ChartDataExtractor().Extract(workbook, chart);
        Assert.Equal(["c1", "c2", "c3"], data.Categories);
        Assert.Equal([1.5, 2.5, 3.5], data.Series[1].Across);
        Assert.Null(data.Series[0].Across);
    }

    [Fact]
    public void Series_that_cannot_be_combined_are_declared()
    {
        var file = Edited(Written(Book(Mixed(Workbook.CreateDefault().Sheets[0].Name))), text => text.Replace("scatterChart", "bubbleChart", StringComparison.Ordinal));

        var workbook = new XlsxReader().Read(new MemoryStream(file)).Value!;

        Assert.Equal(1, Chart(workbook).LeftOutSeries);
        Assert.Contains(new XlsxSpreadsheetWriter().CheckFidelity(workbook).Losses, loss => loss.Code == "XLSX255");
    }

    [Fact]
    public void Axes_and_caches_carry_the_format_of_the_cells()
    {
        var workbook = Book(new ChartDefinition { Id = "chart", Type = ChartType.Column, SourceSheet = string.Empty, SourceRange = "A1:B4", ShowDataLabels = true });
        var written = Written(workbook);
        var text = string.Empty;
        Edited(written, chart => text = chart);

        Assert.Contains("<c:formatCode>#,##0.00 \"€\"</c:formatCode>", text, StringComparison.Ordinal);
        Assert.Equal(2, System.Text.RegularExpressions.Regex.Matches(text, "<c:numFmt [^>]*sourceLinked=\"1\"").Count);
        var read = Chart(new XlsxReader().Read(new MemoryStream(written)).Value!);
        Assert.Null(read.ValueAxis.NumberFormat);
        Assert.Equal("#,##0.00 \"€\"", new ChartDataExtractor().Extract(workbook, Chart(workbook)).Series[0].FormatCode);
    }

    [Fact]
    public void Labels_with_a_cell_field_show_the_cells()
    {
        var field = new DocumentFormat.OpenXml.Drawing.Charts.DataLabels(
            "<c:dLbls xmlns:c=\"http://schemas.openxmlformats.org/drawingml/2006/chart\" xmlns:a=\"http://schemas.openxmlformats.org/drawingml/2006/main\"><c:dLbl><c:idx val=\"0\"/><c:tx><c:rich><a:bodyPr/><a:p><a:fld id=\"{0E1C2B3A-1111-4111-8111-111111111111}\" type=\"CELLRANGE\"><a:t>[CELLRANGE]</a:t></a:fld></a:p></c:rich></c:tx></c:dLbl></c:dLbls>");

        Assert.True(new OoxmlLabelRanges().Shows(field));
    }
}
