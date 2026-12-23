using DocumentFormat.OpenXml.Packaging;
using PulseOffice.Charts;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Values;
using Xunit;
using C = DocumentFormat.OpenXml.Drawing.Charts;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round382XyColumnsTests
{
    private static Workbook Sheet(ChartType type, bool firstColumnIsCategory)
    {
        var workbook = new Workbook();
        var sheet = workbook.AddSheet("Data");
        string[] heads = ["X", "Y", "Dim"];
        double[][] columns = [[1, 2, 3, 4], [10, 25, 18, 30], [5, 12, 8, 20]];
        for (var column = 0; column < 3; column++)
        {
            sheet[new CellAddress(0, column)] = new Cell { Value = CellValue.Text(heads[column]) };
            for (var row = 0; row < 4; row++) sheet[new CellAddress(row + 1, column)] = new Cell { Value = CellValue.Number(columns[column][row]) };
        }
        sheet.Objects.Add(new PlacedObject
        {
            Id = "b",
            Anchor = new CellAddress(0, 5),
            Content = new ChartDefinition { Id = "b", Type = type, SourceSheet = "Data", SourceRange = type == ChartType.Bubble ? "A1:C5" : "A1:B5", FirstColumnIsCategory = firstColumnIsCategory },
        });
        return workbook;
    }

    private static OpenXmlElementTexts Written(Workbook workbook)
    {
        using var stream = new MemoryStream();
        new XlsxWriter().Write(workbook, stream);
        stream.Position = 0;
        using var document = SpreadsheetDocument.Open(stream, false);
        var space = document.WorkbookPart!.WorksheetParts.Single().DrawingsPart!.ChartParts.Single().ChartSpace!;
        string Formula<T>() where T : DocumentFormat.OpenXml.OpenXmlElement => string.Join("|", space.Descendants<T>().Select(element => element.Descendants<C.Formula>().First().Text));
        return new OpenXmlElementTexts(Formula<C.XValues>(), Formula<C.YValues>(), Formula<C.BubbleSize>());
    }

    private sealed record OpenXmlElementTexts(string X, string Y, string Size);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_bubble_chart_writes_x_y_and_size_from_their_own_columns(bool firstColumnIsCategory)
    {
        var written = Written(Sheet(ChartType.Bubble, firstColumnIsCategory));

        Assert.Equal("Data!$A$2:$A$5", written.X);
        Assert.Equal("Data!$B$2:$B$5", written.Y);
        Assert.Equal("Data!$C$2:$C$5", written.Size);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_scatter_writes_its_first_column_as_x_and_never_as_a_y_series(bool firstColumnIsCategory)
    {
        var written = Written(Sheet(ChartType.Scatter, firstColumnIsCategory));

        Assert.Equal("Data!$A$2:$A$5", written.X);
        Assert.Equal("Data!$B$2:$B$5", written.Y);
    }

    [Fact]
    public void A_bubble_chart_read_back_plots_the_same_points()
    {
        var workbook = Sheet(ChartType.Bubble, true);
        using var stream = new MemoryStream();
        new XlsxWriter().Write(workbook, stream);
        stream.Position = 0;
        var read = new XlsxReader().Read(stream).Value!;
        var chart = Assert.IsType<ChartDefinition>(Assert.Single(read.Sheets[0].Objects).Content);
        var lanes = new XyChartLanes().Of(chart.Type, new ChartDataExtractor().Extract(read, chart))!;
        var data = new ChartDataExtractor().Extract(read, chart);

        Assert.Equal([1d, 2, 3, 4], lanes.X);
        Assert.Equal([10d, 25, 18, 30], data.Series[lanes.Plotted[0].Series].Values);
        Assert.Equal([5d, 12, 8, 20], data.Series[lanes.Plotted[0].Size!.Value].Values);
    }

    [Fact]
    public void Labels_with_several_parts_write_the_separator_drawn_and_read_it_back()
    {
        var workbook = Sheet(ChartType.Scatter, true);
        var placed = workbook.Sheets[0].Objects[0];
        workbook.Sheets[0].Objects[0] = placed with
        {
            Content = ((ChartDefinition)placed.Content) with { ShowDataLabels = true, DataLabels = new ChartDataLabelOptions { ShowCategory = true, Separator = " / " } },
        };
        using var stream = new MemoryStream();
        new XlsxWriter().Write(workbook, stream);
        stream.Position = 0;
        using (var document = SpreadsheetDocument.Open(stream, false))
            Assert.Equal(" / ", document.WorkbookPart!.WorksheetParts.Single().DrawingsPart!.ChartParts.Single().ChartSpace!.Descendants<C.Separator>().First().Text);
        stream.Position = 0;
        var chart = Assert.IsType<ChartDefinition>(Assert.Single(new XlsxReader().Read(stream).Value!.Sheets[0].Objects).Content);

        Assert.Equal(" / ", chart.DataLabels.Separator);
    }
}
