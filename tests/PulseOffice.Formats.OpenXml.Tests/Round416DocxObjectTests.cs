using DocumentFormat.OpenXml.Packaging;
using PulseOffice.Documents;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Marks;
using PulseOffice.Documents.Objects;
using PulseOffice.Documents.Styles;
using PulseOffice.Drawing.Assets;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Formats.OpenXml.Wordprocessing;
using PulseOffice.Foundation.Units;
using PulseOffice.Text.Rich;
using Xunit;
using DW = DocumentFormat.OpenXml.Drawing.Wordprocessing;
using WPS = DocumentFormat.OpenXml.Office2010.Word.DrawingShape;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round416DocxObjectTests
{
    private readonly DocxComposer _composer = new(new DirectFormatting(), new DefaultStyleSheetFactory());

    private static readonly ObjectContour Triangle = new([new(0.5, 0), new(1, 1), new(0, 1)]) { Edited = false };

    private TextDocument Document(AnchoredContent content, Action<AnchoredObject> change)
    {
        var document = new TextDocument(new DefaultStyleSheetFactory().Create());
        document.Body.Replace([new ParagraphBlock("p1", "Body") { Marks = [new ObjectMark(0, "o")] }]);
        var item = new AnchoredObject("o", new CharacterAnchor("p1"), content, new DocumentSize(Twip.FromCentimeters(4), Twip.FromCentimeters(3)));
        change(item);
        document.Objects.Add(item);
        return document;
    }

    private MemoryStream Written(TextDocument document)
    {
        var stream = new MemoryStream();
        Assert.True(_composer.Writer(DocxFlavour.Document).Write(document, stream).Succeeded);
        stream.Position = 0;
        return stream;
    }

    private AnchoredObject Read(Stream stream) => Assert.Single(_composer.Reader(DocxFlavour.Document).Read(stream).Value!.Objects.All);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_wrap_polygon_worked_out_by_the_application_is_kept_with_its_kind(bool through)
    {
        var document = Document(new EmbeddedContent(new RasterImageObject { Id = "r", Data = new byte[] { 1 }, MediaType = "image/png" }), item =>
        {
            item.WrapContour = true;
            item.WrapInsideContour = through;
            item.Contour = Triangle;
        });

        using var stream = Written(document);
        using (var package = WordprocessingDocument.Open(stream, false))
        {
            var polygon = package.MainDocumentPart!.Document!.Descendants<DW.WrapPolygon>().Single();
            Assert.False(polygon.Edited!.Value);
            Assert.Equal(through, polygon.Parent is DW.WrapThrough);
        }
        stream.Position = 0;
        var read = Read(stream);

        Assert.Equal(Triangle, read.Contour);
        Assert.Equal((true, through), (read.WrapContour, read.WrapInsideContour));
    }

    [Fact]
    public void A_plain_rectangle_polygon_is_no_contour()
    {
        using var stream = Written(Document(new EmbeddedContent(new RasterImageObject { Id = "r", Data = new byte[] { 1 }, MediaType = "image/png" }), item => item.WrapContour = true));

        var read = Read(stream);

        Assert.True(read.WrapContour);
        Assert.Null(read.Contour);
    }

    [Fact]
    public void The_text_layout_of_a_shape_crosses_the_docx()
    {
        var shape = new ShapeObject { Id = "s", Shape = ShapeKind.Rectangle };
        shape = shape with
        {
            Style = shape.Style with
            {
                Text = shape.Style.Text with { Autofit = TextAutofit.ResizeShape, Wrap = false, Layout = new TextLayout { Flow = TextFlow.Vertical270, Columns = 2, ColumnSpacing = 9 } },
            },
        };

        using var stream = Written(Document(new EmbeddedContent(shape, new BlockContainer([new ParagraphBlock("s1", "Side")])), _ => { }));
        var text = ((ShapeObject)((EmbeddedContent)Read(stream).Content).Value).Style.Text;

        Assert.Equal((TextFlow.Vertical270, 2, 9d), (text.Layout.Flow, text.Layout.Columns, text.Layout.ColumnSpacing));
        Assert.Equal((TextAutofit.ResizeShape, false), (text.Autofit, text.Wrap));
    }

    [Fact]
    public void A_text_box_with_turned_text_is_read_as_a_shape_that_turns_it()
    {
        using var stream = Written(Document(new TextBoxContent(new BlockContainer([new ParagraphBlock("s1", "Side")])), _ => { }));
        using (var package = WordprocessingDocument.Open(stream, true))
        {
            var body = package.MainDocumentPart!.Document!.Descendants<WPS.TextBodyProperties>().Single();
            body.Vertical = DocumentFormat.OpenXml.Drawing.TextVerticalValues.Vertical270;
        }
        stream.Position = 0;

        var content = Assert.IsType<EmbeddedContent>(Read(stream).Content);

        var style = Assert.IsType<ShapeObject>(content.Value).Style;
        Assert.Equal(TextFlow.Vertical270, style.Text.Layout.Flow);
        Assert.False(style.Fill.IsVisible);
        Assert.Equal("Side", content.Story!.Blocks.OfType<ParagraphBlock>().First().Text);
    }
}
