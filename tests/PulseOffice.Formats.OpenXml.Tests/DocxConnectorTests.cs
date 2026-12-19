using PulseOffice.Documents;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Marks;
using PulseOffice.Documents.Objects;
using PulseOffice.Documents.Styles;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Foundation.Units;
using PulseOffice.Formats.OpenXml.Wordprocessing;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class DocxConnectorTests
{
    private readonly DocxComposer _composer = new(new DirectFormatting(), new DefaultStyleSheetFactory());

    [Fact]
    public void A_glued_connector_crosses_docx_with_its_ends_and_path()
    {
        var document = new TextDocument(new DefaultStyleSheetFactory().Create());
        document.Body.Replace([new ParagraphBlock("p1", "Body") { Marks = [new ObjectMark(0, "a"), new ObjectMark(0, "b"), new ObjectMark(0, "c")] }]);
        var size = new DocumentSize(Twip.FromCentimeters(2), Twip.FromCentimeters(1));
        document.Objects.Add(new AnchoredObject("a", new CharacterAnchor("p1"), new EmbeddedContent(new ShapeObject { Id = "sa", Shape = ShapeKind.Rectangle }), size));
        document.Objects.Add(new AnchoredObject("b", new CharacterAnchor("p1"), new EmbeddedContent(new ShapeObject { Id = "sb", Shape = ShapeKind.Rectangle }), size));
        var path = new ShapeOutline([new ShapeFigure([new MoveSegment(new ShapePoint(0, 0)), new LineSegment(new ShapePoint(0.5, 0)), new LineSegment(new ShapePoint(0.5, 1)), new LineSegment(new ShapePoint(1, 1))]) { Filled = false }]);
        var connector = new ConnectorObject { Id = "k", Start = new ConnectorEndpoint("a", ConnectorSite.Right), End = new ConnectorEndpoint("b"), Path = path };
        document.Objects.Add(new AnchoredObject("c", new CharacterAnchor("p1"), new EmbeddedContent(connector), size));

        var writer = _composer.Writer(DocxFlavour.Document);
        Assert.DoesNotContain(writer.CheckFidelity(document).Losses, loss => loss.Code == "DOCX002");
        using var stream = new MemoryStream();
        Assert.True(writer.Write(document, stream).Succeeded);
        stream.Position = 0;
        var read = _composer.Reader(DocxFlavour.Document).Read(stream).Value!;

        var placed = read.Objects.All.Single(item => item.Content is EmbeddedContent { Value: ConnectorObject });
        var back = (ConnectorObject)((EmbeddedContent)placed.Content).Value;
        var shapes = read.Objects.All.Where(item => item.Content is EmbeddedContent { Value: ShapeObject }).Select(item => item.Id).ToList();
        Assert.Equal(shapes[0], back.Start.ObjectId);
        Assert.Equal(ConnectorSite.Right, back.Start.Site);
        Assert.Equal(shapes[1], back.End.ObjectId);
        Assert.Equal(ConnectorSite.Automatic, back.End.Site);
        Assert.Equal(ConnectorKind.Elbow, back.Shape);
        Assert.Equal(4, back.Path.Figures[0].Segments.Count);
    }
}
