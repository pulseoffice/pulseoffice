using System.IO.Compression;
using System.Xml.Linq;
using PulseOffice.Charts;
using PulseOffice.Foundation.Units;
using PulseOffice.Presentations;
using Xunit;

namespace PulseOffice.Formats.Odf.Tests;

public sealed class Round384OdpChartThemeColourTests
{
    private static readonly XNamespace Style = "urn:oasis:names:tc:opendocument:xmlns:style:1.0";
    private static readonly XNamespace Draw = "urn:oasis:names:tc:opendocument:xmlns:drawing:1.0";

    [Fact]
    public void Automatic_series_take_the_theme_accents_and_read_back_as_automatic()
    {
        var themes = new ThemeCatalog();
        var theme = themes.Find("Slate")!;
        var master = new MasterFactory().CreateStandard(theme);
        var deck = new Presentation { Theme = theme, Master = master, Size = SlideSize.Widescreen };
        var slide = new SlideFactory().Create(deck.NextId(), master, SlideLayout.Blank);
        slide.Add(new ObjectElement
        {
            Id = "ch1",
            Bounds = new DocumentRect(Twip.FromCentimeters(2), Twip.FromCentimeters(2), Twip.FromCentimeters(14), Twip.FromCentimeters(9)),
            Content = new ChartDefinition
            {
                Id = "ch1", Type = ChartType.Column, SourceSheet = "", SourceRange = "",
                InlineData = new ChartData(["A"], [new ChartSeries("S1", [1]), new ChartSeries("S2", [2])]),
            },
        });
        deck.AddExisting(slide);
        using var stream = new MemoryStream();
        Assert.True(new OdpWriter().Write(deck, stream).Succeeded);

        using (var zip = new ZipArchive(new MemoryStream(stream.ToArray()), ZipArchiveMode.Read))
        {
            var entry = Assert.Single(zip.Entries, e => e.FullName.StartsWith("Object", StringComparison.Ordinal) && e.FullName.EndsWith("/content.xml", StringComparison.Ordinal));
            using var content = entry.Open();
            var fills = XDocument.Load(content).Descendants(Style + "style")
                .Where(style => ((string?)style.Attribute(Style + "name"))?.StartsWith("pulseoffice-series-", StringComparison.Ordinal) == true)
                .Select(style => ((string?)style.Element(Style + "graphic-properties")?.Attribute(Draw + "fill-color"))?.ToUpperInvariant())
                .ToList();
            var accent2 = theme.Colors.Accent2;
            Assert.Contains($"#{(accent2 >> 16) & 0xFF:X2}{(accent2 >> 8) & 0xFF:X2}{accent2 & 0xFF:X2}", fills);
        }

        stream.Position = 0;
        var read = new OdpReader(themes, new MasterFactory()).Read(stream).Value!;
        var chart = (ChartDefinition)read.Slides[0].Elements.OfType<ObjectElement>().Single().Content;
        Assert.Null(chart.SeriesColors);
    }
}
