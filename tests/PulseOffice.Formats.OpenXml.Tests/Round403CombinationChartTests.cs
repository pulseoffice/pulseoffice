using System.Text.RegularExpressions;
using DocumentFormat.OpenXml.Packaging;
using PulseOffice.Charts;
using PulseOffice.Formats.Odf;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public class Round403CombinationChartTests
{
    private static CellAddress A(string a1)
    {
        Assert.True(CellAddress.TryParseA1(a1, out var address));
        return address;
    }

    private static Workbook Book(ChartDefinition chart)
    {
        var workbook = new Workbook();
        var sheet = workbook.AddSheet("Dati");
        sheet[A("A1")] = new Cell { Value = CellValue.Text("Mese") };
        sheet[A("B1")] = new Cell { Value = CellValue.Text("Costi") };
        sheet[A("C1")] = new Cell { Value = CellValue.Text("Vendite") };
        for (var row = 0; row < 3; row++)
        {
            sheet[A($"A{row + 2}")] = new Cell { Value = CellValue.Text($"M{row + 1}") };
            sheet[A($"B{row + 2}")] = new Cell { Value = CellValue.Number(10 + row) };
            sheet[A($"C{row + 2}")] = new Cell { Value = CellValue.Number(200 + row * 7) };
        }
        sheet.Objects.Add(new PlacedObject { Id = chart.Id, Content = chart, Anchor = A("F2") });
        return workbook;
    }

    private static ChartDefinition Combination() =>
        new ChartDefinition { Id = "grafico1", Type = ChartType.ColumnLine, SourceSheet = "Dati", SourceRange = "A1:C4", LineSeriesIndices = [0] }
            .WithSeriesFormat(1, ChartSeriesFormat.Plain with { SecondaryAxis = true, Trendline = new ChartTrendline(TrendlineKind.Polynomial) { Order = 3 } });

    private static Stream ExcelShapedAreaAndColumns()
    {
        var stream = new MemoryStream();
        new XlsxWriter().Write(Book(Combination()), stream);
        using (var package = SpreadsheetDocument.Open(stream, true))
        {
            var part = package.WorkbookPart!.WorksheetParts.Single().DrawingsPart!.ChartParts.Single();
            string xml;
            using (var reader = new StreamReader(part.GetStream())) xml = reader.ReadToEnd();
            xml = xml.Replace("<c:lineChart>", "<c:areaChart>", StringComparison.Ordinal).Replace("</c:lineChart>", "</c:areaChart>", StringComparison.Ordinal);
            xml = Regex.Replace(xml, "<c:marker>.*?</c:marker>|<c:marker\\s[^>]*/>|<c:smooth\\s[^>]*/>", string.Empty);
            using var writer = new StreamWriter(part.GetStream(FileMode.Create));
            writer.Write(xml);
        }
        stream.Position = 0;
        return stream;
    }

    private static ChartDefinition Read(Stream stream, bool ods = false)
    {
        var result = ods ? new OdsReader().Read(stream) : new XlsxReader().Read(stream);
        Assert.True(result.Succeeded, string.Join("; ", result.Diagnostics));
        return Assert.IsType<ChartDefinition>(Assert.Single(result.Value!.Sheets[0].Objects).Content);
    }

    [Fact]
    public void An_area_and_column_combination_keeps_both_series_the_secondary_axis_and_the_trendline()
    {
        var read = Read(ExcelShapedAreaAndColumns());

        Assert.Equal(ChartType.ColumnLine, read.Type);
        Assert.Equal(ChartType.Area, read.SeriesType(0, 2));
        Assert.Equal(ChartType.Column, read.SeriesType(1, 2));
        Assert.True(read.SeriesFormat(1).SecondaryAxis);
        Assert.Equal(3, read.SeriesFormat(1).Trendline?.Order);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_combination_survives_a_save_in_either_format(bool ods)
    {
        var first = Read(ExcelShapedAreaAndColumns());
        using var stream = new MemoryStream();
        if (ods) new OdsWriter().Write(Book(first), stream);
        else new XlsxWriter().Write(Book(first), stream);
        stream.Position = 0;

        var again = Read(stream, ods);

        Assert.Equal(ChartType.Area, again.SeriesType(0, 2));
        Assert.Equal(ChartType.Column, again.SeriesType(1, 2));
        Assert.True(again.SeriesFormat(1).SecondaryAxis);
        Assert.Equal(TrendlineKind.Polynomial, again.SeriesFormat(1).Trendline?.Kind);
    }

    [Fact]
    public void A_stacked_column_and_line_combination_is_not_reduced_to_its_first_group()
    {
        var stacked = Combination() with { SeriesTypes = [ChartType.Line, ChartType.StackedColumn] };
        using var stream = new MemoryStream();
        new XlsxWriter().Write(Book(stacked), stream);
        stream.Position = 0;

        var read = Read(stream);

        Assert.Equal(ChartType.Line, read.SeriesType(0, 2));
        Assert.Equal(ChartType.StackedColumn, read.SeriesType(1, 2));
    }
}
