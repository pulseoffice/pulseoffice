using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Documents.Objects;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.Drawing.Freeform;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Foundation.Units;
using PulseOffice.UI.Controls.Drawing;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class FolioConnectorGlueTests
{
    private static string Shape(FolioScene scene, string name, double x, double y)
    {
        var objects = scene.Services.GetRequiredService<IFolioObjectEditing>();
        objects.Insert(scene.Editor, new ObjectInsertion(new ShapeObject { Id = name, Shape = ShapeKind.Rectangle }, new DocumentSize(Twip.FromPoints(80), Twip.FromPoints(60)), ObjectAnchorKind.Paragraph, WrapMode.Through));
        var id = scene.Editor.SelectedObjectId!;
        Move(scene, id, x, y);
        return id;
    }

    private static void Move(FolioScene scene, string id, double x, double y)
    {
        scene.Editor.SelectObject(id);
        scene.Services.GetRequiredService<IFolioObjectEditing>().Change(scene.Editor, item =>
        {
            item.Anchor = new PageAnchor(1);
            item.Placement = new ObjectPlacement(Twip.FromPoints(x), Twip.FromPoints(y)) { Horizontal = HorizontalRelation.Page, Vertical = VerticalRelation.Page };
        });
    }

    private static (AnchoredObject Item, ConnectorObject Connector) Connector(FolioScene scene)
    {
        var item = scene.Document.Objects.All.Single(candidate => candidate.Content is EmbeddedContent { Value: ConnectorObject });
        return (item, (ConnectorObject)((EmbeddedContent)item.Content).Value);
    }

    private static FolioScene Drawn(out string first, out string second)
    {
        var scene = new FolioScene();
        first = Shape(scene, "a", 100, 100);
        second = Shape(scene, "b", 300, 300);
        var path = new FreeformPath([new PathFigure([new PathNode(new ShapePoint(140, 130)), new PathNode(new ShapePoint(340, 330))])]);
        Assert.True(scene.Services.GetRequiredService<IFolioDrawingPlacement>().Place(scene.Editor,
            new DrawnSketch(0, PulseOffice.UI.Controls.Drawing.DrawingTool.Connector, false, new SketchResult(path, false)), ConnectorKind.Straight));
        return scene;
    }

    [Fact]
    public Task A_connector_drawn_between_two_shapes_is_glued_and_follows_a_moved_shape() => FolioScene.Session.Dispatch(() =>
    {
        var scene = Drawn(out var first, out var second);
        var (_, connector) = Connector(scene);
        Assert.Equal(first, connector.Start.ObjectId);
        Assert.Equal(second, connector.End.ObjectId);

        _ = scene.Editor.Layout;
        Move(scene, second, 300, 500);
        _ = scene.Editor.Layout;
        var (after, _) = Connector(scene);
        Assert.True(after.Size.Height.Value > Twip.FromPoints(300).Value, $"height {after.Size.Height}");
    }, CancellationToken.None);

    [Fact]
    public Task A_glued_connector_anchored_to_a_paragraph_follows_a_moved_shape() => FolioScene.Session.Dispatch(() =>
    {
        var scene = Drawn(out _, out var second);
        var (item, _) = Connector(scene);
        var paragraph = scene.Document.Body.Blocks.OfType<PulseOffice.Documents.Blocks.ParagraphBlock>().First().Id;
        scene.Editor.SelectObject(item.Id);
        scene.Services.GetRequiredService<IFolioObjectEditing>().Change(scene.Editor, edited =>
        {
            edited.Anchor = new ParagraphAnchor(paragraph);
            edited.Placement = new ObjectPlacement(Twip.FromPoints(40), Twip.FromPoints(40)) { Horizontal = HorizontalRelation.Paragraph, Vertical = VerticalRelation.Paragraph };
        });

        _ = scene.Editor.Layout;
        Move(scene, second, 300, 500);
        _ = scene.Editor.Layout;
        var (after, _) = Connector(scene);
        Assert.IsType<ParagraphAnchor>(after.Anchor);
        Assert.Equal(HorizontalRelation.Paragraph, after.Placement.Horizontal);
        Assert.True(after.Size.Height.Value > Twip.FromPoints(300).Value, $"height {after.Size.Height}");
    }, CancellationToken.None);

    [Fact]
    public Task A_glued_connector_keeps_its_ends_through_odt() => FolioScene.Session.Dispatch(() =>
    {
        var scene = Drawn(out var first, out var second);
        using var stream = new MemoryStream();
        Assert.True(new PulseOffice.Formats.Odf.Odt.OdtWriter().Write(scene.Document, stream).Succeeded);
        stream.Position = 0;
        var read = new PulseOffice.Formats.Odf.Odt.OdtReader().Read(stream).Value!;
        var connector = read.Objects.All.Select(item => item.Content).OfType<EmbeddedContent>().Select(content => content.Value).OfType<ConnectorObject>().Single();
        Assert.Equal(first, connector.Start.ObjectId);
        Assert.Equal(second, connector.End.ObjectId);
    }, CancellationToken.None);

    [Fact]
    public Task A_free_connector_is_hit_near_its_line_only_and_its_box_hugs_the_line() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene();
        var path = new FreeformPath([new PathFigure([new PathNode(new ShapePoint(100, 100)), new PathNode(new ShapePoint(300, 300))])]);
        Assert.True(scene.Services.GetRequiredService<IFolioDrawingPlacement>().Place(scene.Editor,
            new DrawnSketch(0, PulseOffice.UI.Controls.Drawing.DrawingTool.Connector, false, new SketchResult(path, false)), ConnectorKind.Straight));
        var (item, connector) = Connector(scene);
        Assert.False(connector.Start.IsAttached);
        Assert.True(item.Size.Width.Value < Twip.FromPoints(220).Value, $"width {item.Size.Width}");
        var hits = scene.Services.GetRequiredService<IFolioObjectHits>();
        var page = scene.Editor.Layout.Pages[0];
        Assert.Equal(item.Id, hits.At(scene.Document, page, 200, 201)?.ObjectId);
        Assert.Null(hits.At(scene.Document, page, 280, 120));
    }, CancellationToken.None);
}
