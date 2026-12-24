using PulseOffice.Document.Embedding;
using PulseOffice.Documents;
using PulseOffice.Documents.Objects;
using PulseOffice.Drawing.Assets;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Formats.Odf;
using PulseOffice.Formats.Odf.Odt;
using PulseOffice.Formats.Rasterizing;
using PulseOffice.Foundation.Units;
using PulseOffice.Presentations;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Text.Rich;
using Xunit;
using F = PulseOffice.Formats.OpenXml.Tests.Round409ShapeLookFixture;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round417DeckFormatTests(F fixture) : IClassFixture<F>
{
    private readonly SmilTransitionMapper _smil = new();

    [Theory]
    [InlineData("miscShapeWipe", "topToBottom", false, TransitionKind.Flip)]
    [InlineData("miscShapeWipe", "bottomRight", false, TransitionKind.Switch)]
    [InlineData("irisWipe", "rectangle", false, TransitionKind.Zoom)]
    [InlineData("irisWipe", "rectangle", true, TransitionKind.Zoom)]
    [InlineData("waterfallWipe", "horizontalRight", false, TransitionKind.Strips)]
    public void A_plain_pair_is_read_as_its_equivalent_and_written_back_unchanged(string type, string subtype, bool reverse, TransitionKind kind)
    {
        var read = _smil.FromSmil(type, subtype, reverse);

        Assert.Equal(kind, read.Kind);
        Assert.Equal(new SmilTransition(type, subtype, reverse), _smil.ToSmil(read));
    }

    [Theory]
    [InlineData("clockWipe", "clockwiseTwelve")]
    [InlineData("miscShapeWipe", "across")]
    public void A_pair_without_an_equivalent_is_not_taken_for_one_of_our_kinds(string type, string subtype)
    {
        var read = _smil.FromSmil(type, subtype, false);

        Assert.NotEqual(TransitionKind.FerrisWheel, read.Kind);
        Assert.NotEqual(TransitionKind.FallOver, read.Kind);
        Assert.Equal(new SmilTransition(type, subtype, false), _smil.ToSmil(read));
    }

    [Fact]
    public void A_fade_through_a_colour_keeps_it()
    {
        var deck = fixture.Empty();
        deck.Slides[0].Transition = _smil.FromSmil("fade", "fadeOverColor", false, null, "#000000");

        var crossed = fixture.ThroughOdp(fixture.ThroughPptx(deck, out _), out var xml);

        Assert.Contains("smil:fadeColor=\"#000000\"", xml, StringComparison.Ordinal);
        Assert.Equal("fadeOverColor", _smil.ToSmil(crossed.Slides[0].Transition).Subtype);
    }

    private const string Linked = "<a:prstGeom prst=\"rect\"><a:avLst/></a:prstGeom><a:solidFill><a:schemeClr val=\"accent2\"><a:lumMod val=\"60000\"/></a:schemeClr></a:solidFill>";

    private static ShapeFill FillOf(Presentation deck) => deck.Slides[0].Elements
        .Select(element => element switch
        {
            ObjectElement { Content: ShapeObject shape } => shape.Style.Fill,
            TextElement text => text.Backdrop?.Fill,
            _ => null,
        }).OfType<ShapeFill>().First(fill => fill.Kind == ShapeFillKind.Solid);

    [Fact]
    public void A_theme_colour_with_its_modifier_survives_both_formats()
    {
        var deck = fixture.Foreign(F.Box(71, "Linked", Linked));
        var read = FillOf(deck);
        Assert.Equal(ColorRole.Accent2, read.Theme?.Role);

        var odp = fixture.ThroughOdp(deck, out var xml);
        Assert.Contains("fill-complex-color", xml, StringComparison.Ordinal);
        Assert.Equal(read.Theme, FillOf(odp).Theme);

        fixture.ThroughPptx(odp, out var slide);
        Assert.Contains("<a:schemeClr val=\"accent2\"", slide, StringComparison.Ordinal);
        Assert.Contains("lumMod", slide, StringComparison.Ordinal);
    }

    [Fact]
    public void A_default_bullet_hangs_in_both_formats_and_an_explicit_indent_is_kept()
    {
        var paragraph = new TextParagraph("One") { Bullet = true };
        Assert.Equal(TextParagraph.BulletHangingPoints, paragraph.EffectiveMarginLeft);
        Assert.Equal(-TextParagraph.BulletHangingPoints, paragraph.EffectiveIndent);
        var own = paragraph with { MarginLeft = 40, Indent = -10 };
        Assert.Equal((40d, -10d), (own.EffectiveMarginLeft, own.EffectiveIndent));

        var deck = fixture.Empty();
        deck.Slides[0].Add(new TextElement
        {
            Id = "bullets",
            Bounds = new DocumentRect(Twip.FromPoints(50), Twip.FromPoints(50), Twip.FromPoints(300), Twip.FromPoints(100)),
            Text = new RichText(PlaceholderRole.Free, [paragraph, own]),
        });
        foreach (var crossed in new[] { fixture.ThroughOdp(deck), fixture.ThroughPptx(deck) })
        {
            var back = crossed.Slides[0].Elements.OfType<TextElement>().Single(element => element.Text.PlainText.Contains("One", StringComparison.Ordinal)).Text.Paragraphs;
            Assert.Equal(18, back[0].EffectiveMarginLeft, 1);
            Assert.Equal(-18, back[0].EffectiveIndent, 1);
            Assert.Equal(40, back[1].EffectiveMarginLeft, 1);
            Assert.Equal(-10, back[1].EffectiveIndent, 1);
        }
    }

    private static RasterImageObject Oval() => new() { Id = "oval", Data = F.Png, MediaType = "image/png", Clip = ShapeKind.Ellipse };

    private static string Content(MemoryStream stream)
    {
        stream.Position = 0;
        using var archive = new System.IO.Compression.ZipArchive(stream, System.IO.Compression.ZipArchiveMode.Read, leaveOpen: true);
        using var reader = new StreamReader(archive.GetEntry("content.xml")!.Open());
        var text = reader.ReadToEnd();
        stream.Position = 0;
        return text;
    }

    [Fact]
    public void A_picture_cropped_to_a_shape_is_a_filled_shape_in_ods()
    {
        var workbook = new Workbook();
        var sheet = workbook.Sheets.Count > 0 ? workbook.Sheets[0] : workbook.AddSheet("S");
        sheet.Objects.Add(new PlacedObject { Id = "oval", Content = Oval(), Anchor = new CellAddress(1, 1), Size = new DocumentSize(Twip.FromPoints(80), Twip.FromPoints(40)) });
        using var stream = new MemoryStream();
        new OdsWriter().Write(workbook, stream);

        var xml = Content(stream);
        Assert.Contains("ooxml-ellipse", xml, StringComparison.Ordinal);
        Assert.Contains("draw:fill=\"bitmap\"", xml, StringComparison.Ordinal);
        var placed = Assert.Single(new OdsReader().Read(stream).Value!.Sheets[0].Objects);
        var picture = Assert.IsType<RasterImageObject>(placed.Content);
        Assert.Equal(ShapeKind.Ellipse, picture.Clip);
        Assert.Equal(F.Png, picture.Data.ToArray());
    }

    [Fact]
    public void A_picture_cropped_to_a_shape_is_a_filled_shape_in_odt()
    {
        var document = new TextDocument();
        var paragraph = new PulseOffice.Documents.Blocks.ParagraphBlock("p", new TextParagraph("x"));
        document.Body.Add(paragraph);
        document.Objects.Add(new AnchoredObject("oval", new ParagraphAnchor(paragraph.Id), new EmbeddedContent(Oval()), new DocumentSize(Twip.FromPoints(80), Twip.FromPoints(40)))
        {
            Placement = new ObjectPlacement(Twip.FromPoints(10), Twip.FromPoints(20)),
        });
        using var stream = new MemoryStream();
        Assert.True(new OdtWriter().Write(document, stream).Succeeded);

        var xml = Content(stream);
        Assert.Contains("ooxml-ellipse", xml, StringComparison.Ordinal);
        Assert.Contains("draw:fill=\"bitmap\"", xml, StringComparison.Ordinal);
        var item = Assert.Single(new OdtReader().Read(stream).Value!.Objects.All);
        var picture = Assert.IsType<RasterImageObject>(Assert.IsType<EmbeddedContent>(item.Content).Value);
        Assert.Equal(ShapeKind.Ellipse, picture.Clip);
        Assert.Equal((200, 400), (item.Placement.X.Value, item.Placement.Y.Value));
    }

    [Fact]
    public void A_merged_shape_keeps_the_text_of_the_first_one()
    {
        ShapeObject Square(string id, string? text) => new() { Id = id, Shape = ShapeKind.Rectangle, Text = text };

        var merged = new ShapeMerging(new SkiaShapeBooleans(), new ShapeGeometry())
            .Merge(ShapeMerge.Union, [new MergeSource(Square("a", "E"), 0, 0, 100, 100), new MergeSource(Square("b", "R"), 50, 50, 100, 100)], () => "m");

        var shape = Assert.IsType<ShapeObject>(Assert.Single(merged).Shape);
        Assert.Equal("E", shape.Text);
        Assert.NotNull(shape.Computed);
        Assert.Single(new ShapeGeometry().Outline(shape, 150, 150).Figures);
    }

    [Fact]
    public void Shape_text_in_odp_carries_its_size_and_colour_on_the_paragraph_style()
    {
        var deck = fixture.Empty();
        var style = ShapeStyle.Default with { Text = ShapeStyle.Default.Text with { Size = 31, ColorHex = "#123456" } };
        deck.Slides[0].Add(new ObjectElement
        {
            Id = "s",
            Bounds = new DocumentRect(Twip.Zero, Twip.Zero, Twip.FromPoints(100), Twip.FromPoints(100)),
            Content = new ShapeObject { Id = "s", Shape = ShapeKind.Rectangle, Text = "Look", Style = style },
        });

        fixture.ThroughOdp(deck, out var xml);

        Assert.Matches("style:family=\"paragraph\"[^>]*>(?:(?!</style:style>).)*fo:font-size=\"31pt\"", xml);
    }
}
