using System.IO.Compression;
using System.Xml.Linq;
using PulseOffice.Charts;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Formats.Odf.Tests;

public sealed class Round382ChartStyleTests
{
    private static readonly XNamespace Chart = "urn:oasis:names:tc:opendocument:xmlns:chart:1.0";
    private static readonly XNamespace Style = "urn:oasis:names:tc:opendocument:xmlns:style:1.0";
    private static readonly XNamespace Svg = "urn:oasis:names:tc:opendocument:xmlns:svg-compatible:1.0";
    private static readonly XNamespace Fo = "urn:oasis:names:tc:opendocument:xmlns:xsl-fo-compatible:1.0";

    private static Workbook Combo()
    {
        var workbook = new Workbook();
        var sheet = workbook.AddSheet("Data");
        string[] heads = ["Month", "Sales", "Costs"];
        for (var column = 0; column < 3; column++) sheet[new CellAddress(0, column)] = new Cell { Value = CellValue.Text(heads[column]) };
        for (var row = 1; row < 4; row++)
        {
            sheet[new CellAddress(row, 0)] = new Cell { Value = CellValue.Text("M" + row) };
            sheet[new CellAddress(row, 1)] = new Cell { Value = CellValue.Number(row * 10) };
            sheet[new CellAddress(row, 2)] = new Cell { Value = CellValue.Number(row * 4) };
        }
        sheet.Objects.Add(new PlacedObject
        {
            Id = "c",
            Anchor = new CellAddress(0, 5),
            Content = new ChartDefinition { Id = "c", Type = ChartType.ColumnLine, SourceSheet = "Data", SourceRange = "A1:C4", ChartTitle = "Combo" },
        });
        return workbook;
    }

    [Fact]
    public void A_line_series_carries_markers_and_the_default_width_and_the_title_is_bold()
    {
        using var stream = new MemoryStream();
        new OdsWriter().Write(Combo(), stream);
        using var zip = new ZipArchive(new MemoryStream(stream.ToArray()), ZipArchiveMode.Read);
        using var reader = zip.Entries.First(item => item.FullName.EndsWith("content.xml", StringComparison.Ordinal) && item.FullName.Contains('/')).Open();
        var document = XDocument.Load(reader);
        XElement Named(string? name) => document.Descendants(Style + "style").First(style => (string?)style.Attribute(Style + "name") == name);

        var line = document.Descendants(Chart + "series").Single(series => (string?)series.Attribute(Chart + "class") == "chart:line");
        var style = Named((string?)line.Attribute(Chart + "style-name"));
        Assert.Equal("automatic", (string?)style.Element(Style + "chart-properties")?.Attribute(Chart + "symbol-type"));
        Assert.Equal("2.25pt", (string?)style.Element(Style + "graphic-properties")?.Attribute(Svg + "stroke-width"));
        var title = Named((string?)document.Descendants(Chart + "title").First().Attribute(Chart + "style-name"));
        Assert.Equal("bold", (string?)title.Element(Style + "text-properties")?.Attribute(Fo + "font-weight"));

        stream.Position = 0;
        var chart = Assert.IsType<ChartDefinition>(Assert.Single(new OdsReader().Read(stream).Value!.Sheets[0].Objects).Content);
        Assert.Null(chart.SeriesFormat(1).LineWidthPoints);
    }

    [Fact]
    public void A_label_separator_crosses_ods()
    {
        var workbook = Combo();
        var placed = workbook.Sheets[0].Objects[0];
        workbook.Sheets[0].Objects[0] = placed with
        {
            Content = ((ChartDefinition)placed.Content) with { ShowDataLabels = true, DataLabels = new ChartDataLabelOptions { ShowCategory = true, Separator = " / " } },
        };
        using var stream = new MemoryStream();
        new OdsWriter().Write(workbook, stream);
        stream.Position = 0;
        var chart = Assert.IsType<ChartDefinition>(Assert.Single(new OdsReader().Read(stream).Value!.Sheets[0].Objects).Content);

        Assert.Equal(" / ", chart.DataLabels.Separator);
    }
}
