using System.IO.Compression;
using System.Xml.Linq;
using PulseOffice.Charts;
using PulseOffice.Formats.Odf;
using PulseOffice.Foundation.Units;
using PulseOffice.Presentations;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class OdfChartDashTests
{
    private static readonly XNamespace Draw = "urn:oasis:names:tc:opendocument:xmlns:drawing:1.0";

    private static readonly ChartDefinition Chart = new()
    {
        Id = "c",
        Type = ChartType.Line,
        SourceSheet = string.Empty,
        SourceRange = string.Empty,
        InlineData = new ChartData(["a", "b"], [new ChartSeries("s", [1, 2]), new ChartSeries("t", [2, 1])]),
        SeriesFormats = [new ChartSeriesFormat { Dash = LineDash.DashDot, Trendline = new ChartTrendline(TrendlineKind.Linear) }, new ChartSeriesFormat { Dash = LineDash.Dot }],
    };

    private static MemoryStream WithoutOurDash(MemoryStream file)
    {
        file.Position = 0;
        using (var archive = new ZipArchive(file, ZipArchiveMode.Update, leaveOpen: true))
        {
            var entry = archive.Entries.Single(entry => entry.FullName.Contains('/') && entry.FullName.EndsWith("/content.xml", StringComparison.Ordinal));
            var name = entry.FullName;
            XDocument content;
            using (var stream = entry.Open()) content = XDocument.Load(stream);
            Assert.Equal(["DashDot", "Dot", "Dash"], content.Descendants().Attributes(Draw + "stroke-dash").Select(dash => dash.Value).Distinct().OrderBy(value => value == "Dash").ThenBy(value => value, StringComparer.Ordinal));
            content.Descendants().Attributes(XName.Get("line-dash", "urn:pulseoffice:chart")).Remove();
            using var styles = archive.GetEntry(name.Replace("content.xml", "styles.xml", StringComparison.Ordinal))!.Open();
            Assert.Equal(3, XDocument.Load(styles).Descendants(Draw + "stroke-dash").Count());
            entry.Delete();
            using var output = archive.CreateEntry(name).Open();
            content.Save(output);
        }
        file.Position = 0;
        return file;
    }

    private static void Check(ChartDefinition read) =>
        Assert.Equal([LineDash.DashDot, LineDash.Dot], [read.SeriesFormat(0).Dash, read.SeriesFormat(1).Dash]);

    [Fact]
    public void Ods_line_dashes_are_native_styles_of_the_chart_object()
    {
        var workbook = Workbook.CreateDefault();
        workbook.Sheets[0].Objects.Add(new PlacedObject { Id = "c", Content = Chart, Anchor = CellAddress.First, Size = new DocumentSize(Twip.FromCentimeters(8), Twip.FromCentimeters(5)) });
        var file = new MemoryStream();
        new OdsWriter().Write(workbook, file);
        Check((ChartDefinition)new OdsReader().Read(WithoutOurDash(file)).Value!.Sheets[0].Objects.Single().Content);
    }

    [Fact]
    public void Odp_line_dashes_are_native_styles_of_the_chart_object()
    {
        var themes = new ThemeCatalog();
        var master = new MasterFactory().CreateStandard(themes.Default);
        var deck = new Presentation { Theme = themes.Default, Master = master };
        deck.AddExisting(new SlideFactory().Create(deck.NextId(), master, SlideLayout.Blank));
        deck.Slides[0].Add(new ObjectElement { Id = "c", Content = Chart, Bounds = new DocumentRect(Twip.FromCentimeters(1), Twip.FromCentimeters(1), Twip.FromCentimeters(8), Twip.FromCentimeters(5)) });
        var file = new MemoryStream();
        new OdpWriter().Write(deck, file);
        Check((ChartDefinition)new OdpReader(new ThemeCatalog(), new MasterFactory()).Read(WithoutOurDash(file)).Value!.Slides[0].Elements.OfType<ObjectElement>().Single(element => element.Content is ChartDefinition).Content);
    }
}
