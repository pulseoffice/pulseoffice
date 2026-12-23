using System.IO.Compression;
using System.Xml.Linq;
using PulseOffice.Charts;
using PulseOffice.Documents;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Marks;
using PulseOffice.Documents.Objects;
using PulseOffice.Documents.Styles;
using PulseOffice.Foundation.Units;
using Xunit;

namespace PulseOffice.Formats.Odf.Tests;

public sealed class Round387FolioChartColourTests
{
    private static readonly XNamespace Chart = "urn:oasis:names:tc:opendocument:xmlns:chart:1.0";
    private static readonly XNamespace Style = "urn:oasis:names:tc:opendocument:xmlns:style:1.0";
    private static readonly XNamespace Draw = "urn:oasis:names:tc:opendocument:xmlns:drawing:1.0";
    private static readonly XNamespace PulseChart = "urn:pulseoffice:chart";

    [Fact]
    public void A_folio_chart_writes_the_standard_automatic_colours_the_screen_and_docx_use()
    {
        var document = new TextDocumentFactory(new DefaultStyleSheetFactory()).Create();
        document.Body.Replace([new ParagraphBlock("p1", "x")]);
        var chart = new ChartDefinition
        {
            Id = "ch1", Type = ChartType.Column, SourceSheet = "", SourceRange = "",
            InlineData = new ChartData(["A"], [new ChartSeries("S1", [1]), new ChartSeries("S2", [2])]),
        };
        document.Objects.Add(new AnchoredObject("o1", new ParagraphAnchor("p1"), new EmbeddedContent(chart),
            new DocumentSize(Twip.FromCentimeters(6), Twip.FromCentimeters(4))));
        using var stream = new MemoryStream();
        Assert.True(new Odf.Odt.OdtWriter().Write(document, stream).Succeeded);

        using var zip = new ZipArchive(new MemoryStream(stream.ToArray()), ZipArchiveMode.Read);
        var entry = Assert.Single(zip.Entries, e => e.FullName.StartsWith("Object", StringComparison.Ordinal) && e.FullName.EndsWith("/content.xml", StringComparison.Ordinal));
        using var content = entry.Open();
        var xml = XDocument.Load(content);
        var second = xml.Descendants(Style + "style").Single(style => (string?)style.Attribute(Style + "name") == "pulseoffice-series-2");

        Assert.Equal(new ChartPalette().For(1), ((string?)second.Element(Style + "graphic-properties")!.Attribute(Draw + "fill-color"))!, ignoreCase: true);
        Assert.All(xml.Descendants(Chart + "series"), series => Assert.Equal("true", (string?)series.Attribute(PulseChart + "automatic-color")));
    }
}
