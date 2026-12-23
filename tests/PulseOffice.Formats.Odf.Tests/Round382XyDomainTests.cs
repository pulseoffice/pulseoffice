using System.IO.Compression;
using System.Xml.Linq;
using PulseOffice.Charts;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Formats.Odf.Tests;

public sealed class Round382XyDomainTests
{
    private static readonly XNamespace Chart = "urn:oasis:names:tc:opendocument:xmlns:chart:1.0";
    private static readonly XNamespace Table = "urn:oasis:names:tc:opendocument:xmlns:table:1.0";

    private static Workbook Bubbles(bool firstColumnIsCategory)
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
            Content = new ChartDefinition { Id = "b", Type = ChartType.Bubble, SourceSheet = "Data", SourceRange = "A1:C5", FirstColumnIsCategory = firstColumnIsCategory },
        });
        return workbook;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_bubble_chart_is_one_series_with_sizes_as_values_and_y_then_x_as_domains(bool firstColumnIsCategory)
    {
        using var stream = new MemoryStream();
        new OdsWriter().Write(Bubbles(firstColumnIsCategory), stream);
        using var zip = new ZipArchive(new MemoryStream(stream.ToArray()), ZipArchiveMode.Read);
        var entry = zip.Entries.First(item => item.FullName.EndsWith("content.xml", StringComparison.Ordinal) && item.FullName.Contains('/'));
        using var reader = entry.Open();
        var series = Assert.Single(XDocument.Load(reader).Descendants(Chart + "series"));

        Assert.Equal("chart:bubble", (string?)series.Attribute(Chart + "class"));
        Assert.Matches(@"C\$?2:.*C\$?5$", (string?)series.Attribute(Chart + "values-cell-range-address"));
        var domains = series.Elements(Chart + "domain").Select(domain => (string)domain.Attribute(Table + "cell-range-address")!).ToList();
        Assert.Equal(2, domains.Count);
        Assert.Matches(@"B\$?2:.*B\$?5$", domains[0]);
        Assert.Matches(@"A\$?2:.*A\$?5$", domains[1]);
    }

    [Fact]
    public void A_bubble_chart_read_back_from_ods_plots_the_same_points()
    {
        using var stream = new MemoryStream();
        new OdsWriter().Write(Bubbles(true), stream);
        stream.Position = 0;
        var read = new OdsReader().Read(stream).Value!;
        var chart = Assert.IsType<ChartDefinition>(Assert.Single(read.Sheets[0].Objects).Content);
        var data = new ChartDataExtractor().Extract(read, chart);
        var lanes = new XyChartLanes().Of(chart.Type, data)!;

        Assert.Equal([1d, 2, 3, 4], lanes.X);
        Assert.Equal([10d, 25, 18, 30], data.Series[lanes.Plotted[0].Series].Values);
        Assert.Equal([5d, 12, 8, 20], data.Series[lanes.Plotted[0].Size!.Value].Values);
    }
}
