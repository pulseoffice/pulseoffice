using System.IO.Compression;
using PulseOffice.Document.Embedding;
using PulseOffice.Documents;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Marks;
using PulseOffice.Documents.Objects;
using PulseOffice.Documents.Styles;
using PulseOffice.Drawing.Assets;
using PulseOffice.Formats.Odf;
using PulseOffice.Formats.Odf.Odt;
using PulseOffice.Formats.OpenXml.Wordprocessing;
using PulseOffice.Foundation.Units;
using PulseOffice.Presentations;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class LinkedRangePictureTests
{
    private const string Svg = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"40pt\" height=\"20pt\" viewBox=\"0 0 40 20\"><rect width=\"40\" height=\"20\" fill=\"#16A34A\"/></svg>";

    private static readonly SheetRangeLink Link = new(Path.Combine(PulseOffice.Testing.TestTemp.Root, "Budget 2027.xlsx"), "Q1 net", "B2:D9")
    {
        Refresh = RangeLinkRefresh.Every(15),
        Digest = "0123456789abcdef",
    };

    private static readonly DocumentSize Size = new(Twip.FromPoints(40), Twip.FromPoints(20));

    private readonly DocxComposer _composer = new(new DirectFormatting(), new DefaultStyleSheetFactory());

    private static VectorGraphicObject Vector() => new()
    {
        Id = "pic",
        Asset = new VectorAsset { Id = "pic", Name = "Q1", SourceKind = VectorSourceKind.InlineSvg, SvgContent = Svg },
        NaturalSize = Size,
        RangeLink = Link,
    };

    private static TextDocument Document(ObjectAnchor anchor)
    {
        var document = new TextDocument();
        var item = new AnchoredObject("o1", anchor, new EmbeddedContent(Vector()), Size);
        document.Objects.Add(item);
        document.Body.Replace([new ParagraphBlock("p1", "text", DefaultStyleNames.Standard) { Marks = anchor is AsCharacterAnchor ? [new ObjectMark(2, "o1")] : [] }]);
        return document;
    }

    private byte[] Docx(TextDocument document)
    {
        using var buffer = new MemoryStream();
        Assert.True(_composer.Writer(DocxFlavour.Document).Write(document, buffer).Succeeded);
        return buffer.ToArray();
    }

    private TextDocument FromDocx(byte[] data)
    {
        using var stream = new MemoryStream(data);
        return _composer.Reader(DocxFlavour.Document).Read(stream).Value!;
    }

    private static TextDocument ThroughOdt(TextDocument document)
    {
        using var stream = new MemoryStream();
        Assert.True(new OdtWriter().Write(document, stream).Succeeded);
        stream.Position = 0;
        return new OdtReader().Read(stream).Value!;
    }

    private static string Part(byte[] package, string name)
    {
        using var archive = new ZipArchive(new MemoryStream(package));
        using var reader = new StreamReader(archive.GetEntry(name)!.Open());
        return reader.ReadToEnd();
    }

    private static byte[] Edited(byte[] package, string name, Func<string, string> change)
    {
        using var stream = new MemoryStream();
        stream.Write(package);
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Update, true))
        {
            var text = change(Part(package, name));
            archive.GetEntry(name)!.Delete();
            using var writer = new StreamWriter(archive.CreateEntry(name).Open());
            writer.Write(text);
        }
        return stream.ToArray();
    }

    private static EmbeddedObject Content(TextDocument document) => Assert.IsType<EmbeddedContent>(Assert.Single(document.Objects.All).Content).Value;

    [Fact]
    public void A_linked_picture_keeps_its_link_and_refresh_through_docx_and_odt()
    {
        foreach (var anchor in new ObjectAnchor[] { new AsCharacterAnchor("p1"), new ParagraphAnchor("p1") })
        {
            var document = Document(anchor);
            foreach (var read in new[] { FromDocx(Docx(document)), ThroughOdt(document), ThroughOdt(FromDocx(Docx(document))) })
            {
                Assert.Equal(Link, Assert.IsType<VectorGraphicObject>(Content(read)).RangeLink);
                Assert.Equal("text", Assert.IsType<ParagraphBlock>(read.Body.Blocks[0]).Text);
            }
        }
    }

    [Fact]
    public void Docx_holds_the_picture_in_a_native_link_field_that_is_read_without_our_extension()
    {
        var package = Docx(Document(new AsCharacterAnchor("p1")));
        var xml = Part(package, "word/document.xml");
        Assert.Contains("LINK Excel.Sheet.12", xml, StringComparison.Ordinal);
        Assert.Contains("Q1 net!R2C2:R9C4", xml, StringComparison.Ordinal);

        var foreign = FromDocx(Edited(package, "word/document.xml", text => text.Replace("urn:pulseoffice:range-link", "urn:other", StringComparison.Ordinal)));

        Assert.Equal(Link with { Refresh = RangeLinkRefresh.OnOpen, Digest = null }, Content(foreign).RangeLink);
        Assert.Equal("text", Assert.IsType<ParagraphBlock>(foreign.Body.Blocks[0]).Text);
    }

    private static readonly IThemeCatalog Themes = new ThemeCatalog();

    private static readonly IMasterFactory Masters = new MasterFactory();

    private static Presentation Deck(double rotation = 0)
    {
        var theme = Themes.Find("Slate")!;
        var master = Masters.CreateStandard(theme);
        var deck = new Presentation { Theme = theme, Master = master, Size = SlideSize.Widescreen };
        var slide = new SlideFactory().Create(deck.NextId(), master, SlideLayout.Blank);
        slide.Add(new ObjectElement
        {
            Id = "pic",
            Bounds = new DocumentRect(Twip.FromPoints(10), Twip.FromPoints(10), Size.Width, Size.Height),
            RotationDegrees = rotation,
            Content = Vector(),
        });
        deck.AddExisting(slide);
        return deck;
    }

    private static byte[] Pptx(Presentation deck)
    {
        using var stream = new MemoryStream();
        Assert.True(new PptxWriter().Write(deck, stream).Succeeded);
        return stream.ToArray();
    }

    private static ObjectElement Picture(Presentation deck) => Assert.Single(deck.Slides[0].Elements.OfType<ObjectElement>());

    private static Presentation FromPptx(byte[] package) =>
        new PptxReader(Themes, Masters).Read(new MemoryStream(package)).Value!;

    [Fact]
    public void A_linked_picture_keeps_its_link_through_pptx_and_odp_and_pptx_uses_a_linked_object()
    {
        var package = Pptx(Deck());
        Assert.Contains("updateAutomatic=\"1\"", Part(package, "ppt/slides/slide1.xml"), StringComparison.Ordinal);
        Assert.Contains("Budget%202027.xlsx!Q1%20net!R2C2:R9C4", Part(package, "ppt/slides/_rels/slide1.xml.rels"), StringComparison.Ordinal);

        using var odp = new MemoryStream();
        Assert.True(new OdpWriter().Write(Deck(), odp).Succeeded);
        odp.Position = 0;
        foreach (var read in new[] { FromPptx(package), FromPptx(Pptx(Deck(30))), new OdpReader(Themes, Masters).Read(odp).Value! })
            Assert.Equal(Link, Assert.IsType<VectorGraphicObject>(Picture(read).Content).RangeLink);

        var foreign = Picture(FromPptx(Edited(package, "ppt/slides/slide1.xml", text => text.Replace("urn:pulseoffice:range-link", "urn:other", StringComparison.Ordinal))));
        Assert.Equal(Link with { Refresh = RangeLinkRefresh.OnOpen, Digest = null }, foreign.Content.RangeLink);
        Assert.Equal(Size.Width, foreign.Bounds.Width);
    }
}
