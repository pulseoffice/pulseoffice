using System.IO.Compression;
using System.Xml.Linq;
using PulseOffice.Charts;
using PulseOffice.Documents;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Objects;
using PulseOffice.Documents.Styles;
using PulseOffice.Foundation.Units;
using PulseOffice.Presentations;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Formats.Odf.Tests;

public sealed class Round403ChartFrameStyleTests
{
    private static readonly XNamespace Draw = "urn:oasis:names:tc:opendocument:xmlns:drawing:1.0";
    private static readonly XNamespace Style = "urn:oasis:names:tc:opendocument:xmlns:style:1.0";

    private static ChartDefinition Inline() => new()
    {
        Id = "ch1", Type = ChartType.Column, SourceSheet = "", SourceRange = "",
        InlineData = new ChartData(["A", "B"], [new ChartSeries("S", [1, 2])]),
    };

    private static void AssertUnfilledChartFrame(byte[] package)
    {
        using var zip = new ZipArchive(new MemoryStream(package), ZipArchiveMode.Read);
        using var stream = zip.GetEntry("content.xml")!.Open();
        var content = XDocument.Load(stream);
        var frame = Assert.Single(content.Descendants(Draw + "frame"), element => element.Element(Draw + "object") is not null);
        var name = (string?)frame.Attribute(Draw + "style-name");
        Assert.NotNull(name);
        var style = Assert.Single(content.Descendants(Style + "style"), element => (string?)element.Attribute(Style + "name") == name);
        var properties = style.Element(Style + "graphic-properties")!;
        Assert.Equal("none", (string?)properties.Attribute(Draw + "fill"));
        Assert.Equal("none", (string?)properties.Attribute(Draw + "stroke"));
    }

    [Fact]
    public void A_ledger_chart_frame_has_a_graphic_style_without_fill_or_line()
    {
        var workbook = new Workbook();
        var sheet = workbook.AddSheet("Dati");
        Assert.True(CellAddress.TryParseA1("A1", out var a1));
        sheet[a1] = new Cell { Value = CellValue.Number(1) };
        sheet.Objects.Add(new PlacedObject { Id = "ch1", Content = Inline(), Anchor = a1 });
        using var stream = new MemoryStream();
        new OdsWriter().Write(workbook, stream);

        AssertUnfilledChartFrame(stream.ToArray());
    }

    [Fact]
    public void A_deck_chart_frame_has_a_graphic_style_without_fill_or_line()
    {
        var theme = new ThemeCatalog().Find("Slate")!;
        var master = new MasterFactory().CreateStandard(theme);
        var deck = new Presentation { Theme = theme, Master = master, Size = SlideSize.Widescreen };
        var slide = new SlideFactory().Create(deck.NextId(), master, SlideLayout.Blank);
        slide.Add(new ObjectElement
        {
            Id = "ch1",
            Bounds = new DocumentRect(Twip.FromCentimeters(2), Twip.FromCentimeters(2), Twip.FromCentimeters(14), Twip.FromCentimeters(9)),
            Content = Inline(),
        });
        deck.AddExisting(slide);
        using var stream = new MemoryStream();
        Assert.True(new OdpWriter().Write(deck, stream).Succeeded);

        AssertUnfilledChartFrame(stream.ToArray());
    }

    [Fact]
    public void A_folio_chart_frame_has_a_graphic_style_without_fill_or_line()
    {
        var document = new TextDocumentFactory(new DefaultStyleSheetFactory()).Create();
        document.Body.Replace([new ParagraphBlock("p1", "Testo")]);
        document.Objects.Add(new AnchoredObject("o1", new ParagraphAnchor("p1"), new EmbeddedContent(Inline()),
            new DocumentSize(Twip.FromCentimeters(6), Twip.FromCentimeters(4))));
        using var stream = new MemoryStream();
        Assert.True(new Odf.Odt.OdtWriter().Write(document, stream).Succeeded);

        AssertUnfilledChartFrame(stream.ToArray());
    }
}
