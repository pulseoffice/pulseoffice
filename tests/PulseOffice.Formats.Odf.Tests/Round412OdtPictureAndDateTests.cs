using System.IO.Compression;
using System.Xml.Linq;
using PulseOffice.Documents;
using PulseOffice.Documents.Annotations;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Marks;
using PulseOffice.Documents.Objects;
using PulseOffice.Documents.Styles;
using PulseOffice.Drawing.Assets;
using PulseOffice.Formats.Odf.Odt;
using PulseOffice.Foundation.Units;
using Xunit;

namespace PulseOffice.Formats.Odf.Tests;

public sealed class Round412OdtPictureAndDateTests
{
    private static readonly XNamespace Draw = "urn:oasis:names:tc:opendocument:xmlns:drawing:1.0";
    private static readonly XNamespace Svg = "urn:oasis:names:tc:opendocument:xmlns:svg-compatible:1.0";
    private static readonly XNamespace Dc = "http://purl.org/dc/elements/1.1/";

    [Fact]
    public void An_svg_picture_keeps_its_title_description_and_aspect_lock()
    {
        var document = Document();
        var vector = new VectorGraphicObject
        {
            Id = "v1",
            Asset = new VectorAsset { Id = "a1", Name = "a1", SourceKind = VectorSourceKind.InlineSvg, SvgContent = "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 10 10\"/>" },
            Title = "T4",
            Description = "svg alt",
            AspectLock = false,
        };
        document.Objects.Add(new AnchoredObject("o1", new ParagraphAnchor("p1"), new EmbeddedContent(vector), new DocumentSize(Twip.FromCentimeters(2), Twip.FromCentimeters(2))));

        var bytes = Written(document);
        var frame = Content(bytes).Descendants(Draw + "frame").Single();
        Assert.Equal("T4", (string?)frame.Element(Svg + "title"));
        Assert.Equal("svg alt", (string?)frame.Element(Svg + "desc"));

        var read = (VectorGraphicObject)((EmbeddedContent)Assert.Single(new OdtReader().Read(new MemoryStream(bytes)).Value!.Objects.All).Content).Value;
        Assert.Equal(("T4", "svg alt", (bool?)false), (read.Title, read.Description, read.AspectLock));
    }

    [Fact]
    public void A_rotated_anchored_picture_also_states_its_position()
    {
        var document = Document();
        var image = new RasterImageObject { Id = "r", Data = new byte[] { 1 }, MediaType = "image/png" };
        var placed = new AnchoredObject("o1", new CharacterAnchor("p1"), new EmbeddedContent(image), new DocumentSize(Twip.FromCentimeters(4), Twip.FromCentimeters(2.5)))
        {
            Placement = new ObjectPlacement(Twip.FromCentimeters(5.5), Twip.Zero),
            RotationDegrees = 30,
        };
        document.Objects.Add(placed);

        var bytes = Written(document);
        var frame = Content(bytes).Descendants(Draw + "frame").Single();
        Assert.NotNull(frame.Attribute(Draw + "transform"));
        Assert.NotNull(frame.Attribute(Svg + "x"));

        var read = Assert.Single(new OdtReader().Read(new MemoryStream(bytes)).Value!.Objects.All);
        Assert.InRange(Math.Abs(placed.Placement.X.Value - read.Placement.X.Value), 0, 2);
        Assert.Equal(30.0, read.RotationDegrees, 3);
    }

    [Fact]
    public void Change_and_comment_dates_are_written_as_wall_time_without_a_zone()
    {
        var ten = new DateTimeOffset(new DateTime(2026, 12, 1, 10, 0, 0), TimeZoneInfo.Local.GetUtcOffset(new DateTime(2026, 12, 1, 10, 0, 0)));
        var document = new TextDocument(new DefaultStyleSheetFactory().Create());
        document.Body.Add(new ParagraphBlock("p1", "text", DefaultStyleNames.Standard) { Marks = [new CommentMark(0, "c", MarkEdge.Point)] });
        document.Comments.Add(new Comment("c", "Ada", ten, new BlockContainer([new ParagraphBlock("q", "nota")])));

        var date = Content(Written(document)).Descendants(Dc + "date").Single().Value;

        Assert.StartsWith("2026-12-01T10:00:00", date, StringComparison.Ordinal);
        Assert.DoesNotContain("Z", date, StringComparison.Ordinal);
        Assert.DoesNotContain("+", date, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Europe/Rome")]
    [InlineData("America/New_York")]
    public void Moments_that_wall_time_cannot_tell_keep_their_offset(string zone)
    {
        var moments = new RecordedMoments(TimeZoneInfo.FindSystemTimeZoneById(zone));
        foreach (var hour in Enumerable.Range(0, 24))
        {
            var autumn = new DateTimeOffset(2026, zone.StartsWith('E') ? 10 : 11, zone.StartsWith('E') ? 25 : 1, hour, 30, 0, TimeSpan.Zero).AddTicks(7);
            Assert.Equal(autumn, moments.Read(moments.WriteUnzoned(autumn)));
        }

        Assert.Equal(default(DateTimeOffset), moments.Read(moments.WriteUnzoned(default)));
        Assert.Equal("2026-12-01T10:00:00", moments.WriteUnzoned(moments.Read("2026-12-01T10:00:00")!.Value));
    }

    private static TextDocument Document()
    {
        var document = new TextDocument(new DefaultStyleSheetFactory().Create());
        document.Body.Add(new ParagraphBlock("p1", "text", DefaultStyleNames.Standard));
        return document;
    }

    private static byte[] Written(TextDocument document)
    {
        using var stream = new MemoryStream();
        Assert.True(new OdtWriter().Write(document, stream).Succeeded);
        return stream.ToArray();
    }

    private static XDocument Content(byte[] bytes)
    {
        using var archive = new ZipArchive(new MemoryStream(bytes));
        using var entry = archive.GetEntry("content.xml")!.Open();
        return XDocument.Load(entry);
    }
}
