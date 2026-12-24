using System.IO.Compression;
using System.Xml.Linq;
using PulseOffice.Document.Embedding;
using PulseOffice.Documents;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Marks;
using PulseOffice.Documents.Objects;
using PulseOffice.Documents.Styles;
using PulseOffice.Drawing.Assets;
using PulseOffice.Formats.Odf.Odt;
using PulseOffice.Foundation.Units;
using Xunit;

namespace PulseOffice.Formats.Odf.Tests;

public sealed class Round416OdtObjectTests
{
    private static readonly XNamespace Draw = "urn:oasis:names:tc:opendocument:xmlns:drawing:1.0";
    private static readonly XNamespace Svg = "urn:oasis:names:tc:opendocument:xmlns:svg-compatible:1.0";
    private static readonly XNamespace Style = "urn:oasis:names:tc:opendocument:xmlns:style:1.0";

    private static readonly EmbeddedContent Picture = new(new RasterImageObject { Id = "r", Data = new byte[] { 1 }, MediaType = "image/png", PixelWidth = 200, PixelHeight = 100 });

    [Fact]
    public void An_inline_picture_stands_on_the_baseline()
    {
        var bytes = Written(new AsCharacterAnchor("p1"), Picture, item => item.Placement = item.Placement with { Vertical = VerticalRelation.Page, VerticalAlign = ObjectAlignment.Center });

        var graphic = Graphic(bytes);
        Assert.Equal(("top", "baseline"), ((string?)graphic.Attribute(Style + "vertical-pos"), (string?)graphic.Attribute(Style + "vertical-rel")));
        var read = Read(bytes);
        Assert.Equal((VerticalRelation.Page, ObjectAlignment.Center, 0), (read.Placement.Vertical, read.Placement.VerticalAlign, read.Placement.Y.Value));
    }

    [Fact]
    public void Inline_pictures_of_earlier_files_still_read_on_the_baseline()
    {
        var bytes = Rewritten(Written(new AsCharacterAnchor("p1"), Picture, _ => { }), content => content.Replace("style:vertical-pos=\"top\"", "style:vertical-pos=\"from-top\"", StringComparison.Ordinal)
            .Replace("style:vertical-rel=\"baseline\"", "style:vertical-rel=\"paragraph\"", StringComparison.Ordinal));

        var read = Read(bytes);

        Assert.IsType<AsCharacterAnchor>(read.Anchor);
        Assert.Equal(new ObjectPlacement(Twip.Zero, Twip.Zero), read.Placement);
    }

    [Fact]
    public void An_inline_formula_is_lowered_by_its_descent()
    {
        var formula = new FormulaObject { Id = "f", Expression = "a over b", FontSize = 12 };
        var bytes = Written(new AsCharacterAnchor("p1"), new EmbeddedContent(formula), _ => { });

        Assert.Equal("from-top", (string?)Graphic(bytes).Attribute(Style + "vertical-pos"));
        var raised = (string?)Content(bytes).Descendants(Draw + "frame").Single().Attribute(Svg + "y");
        Assert.StartsWith("-", raised, StringComparison.Ordinal);
        Assert.Equal(0, Read(bytes).Placement.Y.Value);
    }

    [Fact]
    public void Tight_wrapping_without_a_polygon_does_not_ask_for_an_automatic_contour()
    {
        var bytes = Written(new CharacterAnchor("p1"), Picture, item => item.WrapContour = true);

        Assert.Null(Graphic(bytes).Attribute(Style + "wrap-contour"));
        Assert.True(Read(bytes).WrapContour);
    }

    [Theory]
    [InlineData(false, "outside")]
    [InlineData(true, "full")]
    public void A_wrap_polygon_keeps_its_kind_and_origin(bool through, string mode)
    {
        var contour = new ObjectContour([new(0.5, 0), new(1, 1), new(0, 1)]) { Edited = false };
        var bytes = Written(new CharacterAnchor("p1"), Picture, item =>
        {
            item.WrapContour = true;
            item.WrapInsideContour = through;
            item.Contour = contour;
        });

        Assert.Equal(("true", mode), ((string?)Graphic(bytes).Attribute(Style + "wrap-contour"), (string?)Graphic(bytes).Attribute(Style + "wrap-contour-mode")));
        var polygon = Content(bytes).Descendants(Draw + "contour-polygon").Single();
        Assert.Equal(("200px", "100px", "false"), ((string?)polygon.Attribute(Svg + "width"), (string?)polygon.Attribute(Svg + "height"), (string?)polygon.Attribute(Draw + "recreate-on-edit")));
        var read = Read(bytes);
        Assert.Equal((true, through, contour), (read.WrapContour, read.WrapInsideContour, read.Contour));
    }

    private static byte[] Written(ObjectAnchor anchor, EmbeddedContent content, Action<AnchoredObject> change)
    {
        var document = new TextDocument(new DefaultStyleSheetFactory().Create());
        document.Body.Add(new ParagraphBlock("p1", "text", DefaultStyleNames.Standard) { Marks = [new ObjectMark(0, "o1")] });
        var item = new AnchoredObject("o1", anchor, content, new DocumentSize(Twip.FromCentimeters(2), Twip.FromCentimeters(1)));
        change(item);
        document.Objects.Add(item);
        using var stream = new MemoryStream();
        Assert.True(new OdtWriter().Write(document, stream).Succeeded);
        return stream.ToArray();
    }

    private static AnchoredObject Read(byte[] bytes) => Assert.Single(new OdtReader().Read(new MemoryStream(bytes)).Value!.Objects.All);

    private static XElement Graphic(byte[] bytes)
    {
        var content = Content(bytes);
        var name = (string?)content.Descendants(Draw + "frame").Single().Attribute(Draw + "style-name");
        return content.Descendants(Style + "style").Single(style => (string?)style.Attribute(Style + "name") == name && (string?)style.Attribute(Style + "family") == "graphic").Element(Style + "graphic-properties")!;
    }

    private static XDocument Content(byte[] bytes)
    {
        using var archive = new ZipArchive(new MemoryStream(bytes));
        using var entry = archive.GetEntry("content.xml")!.Open();
        return XDocument.Load(entry);
    }

    private static byte[] Rewritten(byte[] bytes, Func<string, string> change)
    {
        using var stream = new MemoryStream();
        stream.Write(bytes);
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Update, leaveOpen: true))
        {
            var entry = archive.GetEntry("content.xml")!;
            string text;
            using (var reader = new StreamReader(entry.Open())) text = reader.ReadToEnd();
            entry.Delete();
            using var writer = new StreamWriter(archive.CreateEntry("content.xml").Open());
            writer.Write(change(text));
        }
        return stream.ToArray();
    }
}
