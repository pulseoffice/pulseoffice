using System.IO.Compression;
using System.Xml.Linq;
using PulseOffice.Document.Embedding;
using PulseOffice.Formats.Packaging;
using PulseOffice.Foundation.Units;
using PulseOffice.Presentations;
using Xunit;

namespace PulseOffice.Formats.Odf.Tests;

public sealed class Round405OdpTableAndEmbeddedObjectTests
{
    private static readonly XNamespace Text = "urn:oasis:names:tc:opendocument:xmlns:text:1.0";
    private static readonly XNamespace Style = "urn:oasis:names:tc:opendocument:xmlns:style:1.0";
    private static readonly XNamespace Fo = "urn:oasis:names:tc:opendocument:xmlns:xsl-fo-compatible:1.0";
    private static readonly XNamespace Draw = "urn:oasis:names:tc:opendocument:xmlns:drawing:1.0";
    private static readonly XNamespace Xlink = "http://www.w3.org/1999/xlink";
    private static readonly XNamespace Table = "urn:oasis:names:tc:opendocument:xmlns:table:1.0";
    private static readonly XNamespace Manifest = "urn:oasis:names:tc:opendocument:xmlns:manifest:1.0";

    private readonly IThemeCatalog _themes = new ThemeCatalog();
    private readonly IMasterFactory _masters = new MasterFactory();
    private readonly ISlideFactory _slides = new SlideFactory();

    private Presentation Deck(EmbeddedObject content)
    {
        var theme = _themes.Find("Light")!;
        var master = _masters.CreateStandard(theme);
        var deck = new Presentation { Theme = theme, Master = master, Size = SlideSize.Widescreen };
        var slide = _slides.Create(deck.NextId(), master, SlideLayout.Blank);
        deck.AddExisting(slide);
        slide.Add(new ObjectElement { Id = content.Id, Bounds = new DocumentRect(new Twip(500), new Twip(500), new Twip(6000), new Twip(3000)), Content = content });
        return deck;
    }

    private (ZipArchive Zip, Presentation Back) RoundTrip(Presentation deck)
    {
        var buffer = new MemoryStream();
        Assert.True(new OdpWriter().Write(deck, buffer).Succeeded);
        var zip = new ZipArchive(new MemoryStream(buffer.ToArray()), ZipArchiveMode.Read);
        buffer.Position = 0;
        return (zip, new OdpReader(_themes, _masters).Read(buffer).Value!);
    }

    private XDocument Part(ZipArchive zip, string name)
    {
        using var stream = zip.GetEntry(name)!.Open();
        return XDocument.Load(stream);
    }

    [Fact]
    public void Table_text_size_is_written_on_every_cell_paragraph_and_read_back()
    {
        var table = new DataTableObject
        {
            Id = "t1",
            Query = new DataQuerySource { ConnectionId = "", Sql = "" },
            Snapshot = new DataSnapshot { Columns = [new DataColumn("Head", DataValueKind.Text)], Rows = [["1"]] },
        };
        var (zip, back) = RoundTrip(Deck(table));
        using (zip)
        {
            var content = Part(zip, "content.xml");
            var styles = content.Descendants(Style + "style").ToDictionary(style => (string)style.Attribute(Style + "name")!);
            var paragraphs = content.Descendants(Table + "table-cell").Elements(Text + "p").ToList();
            Assert.Equal(2, paragraphs.Count);
            Assert.All(paragraphs, paragraph => Assert.Equal("11pt",
                (string?)styles[(string)paragraph.Attribute(Text + "style-name")!].Element(Style + "text-properties")!.Attribute(Fo + "font-size")));
        }
        Assert.Equal(11, back.Slides[0].Elements.OfType<ObjectElement>().Select(o => o.Content).OfType<DataTableObject>().Single().Style.FontSize);
    }

    [Fact]
    public void An_embedded_spreadsheet_is_an_odf_sub_document_and_comes_back_as_the_same_spreadsheet()
    {
        var ods = Spreadsheet();
        var packaged = new PackagedObject { Id = "ole1", FileName = "Range.ods", MediaType = OdfPackage.MimeTypes.Spreadsheet, Data = ods, Replacement = Png };
        var (zip, back) = RoundTrip(Deck(packaged));
        using (zip)
        {
            var frame = Part(zip, "content.xml").Descendants(Draw + "object").Single();
            var href = (string)frame.Attribute(Xlink + "href")!;
            Assert.StartsWith("./Object ", href, StringComparison.Ordinal);
            var folder = href[2..];
            Assert.NotNull(zip.GetEntry(folder + "/content.xml"));
            Assert.Contains(Part(zip, "META-INF/manifest.xml").Descendants(Manifest + "file-entry"),
                entry => (string?)entry.Attribute(Manifest + "full-path") == folder + "/" && (string?)entry.Attribute(Manifest + "media-type") == OdfPackage.MimeTypes.Spreadsheet);
            Assert.Empty(Part(zip, "content.xml").Descendants(Draw + "object-ole"));
        }
        var read = back.Slides[0].Elements.OfType<ObjectElement>().Select(o => o.Content).OfType<PackagedObject>().Single();
        Assert.Equal(OdfPackage.MimeTypes.Spreadsheet, read.MediaType);
        using var reopened = OdfPackage.OpenRead(new MemoryStream(read.Data.ToArray()));
        Assert.Equal(OdfPackage.MimeTypes.Spreadsheet, reopened.ReadMimeType());
        Assert.Equal("cell", reopened.ReadXml("content.xml")!.Descendants(Text + "p").Single().Value);
        Assert.Single(back.Slides[0].Elements.OfType<ObjectElement>());
    }

    private static readonly byte[] Png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAAC0lEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");

    private byte[] Spreadsheet()
    {
        var office = XNamespace.Get("urn:oasis:names:tc:opendocument:xmlns:office:1.0");
        using var stream = new MemoryStream();
        using (var package = OdfPackage.Create(stream, OdfPackage.MimeTypes.Spreadsheet))
        {
            package.WriteXml("content.xml", new XDocument(new XElement(office + "document-content",
                new XElement(office + "body", new XElement(office + "spreadsheet",
                    new XElement(Table + "table", new XElement(Table + "table-row", new XElement(Table + "table-cell", new XElement(Text + "p", "cell")))))))));
            package.WriteXml("styles.xml", new XDocument(new XElement(office + "document-styles")));
            package.WriteManifest(OdfPackage.MimeTypes.Spreadsheet, ["content.xml", "styles.xml"]);
        }
        return stream.ToArray();
    }
}
