using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Documents.Objects;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.Drawing.Freeform;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Foundation.Units;
using PulseOffice.UI.Controls.Drawing;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class LinuxF12PolygonGlueTests
{
    private string Polygon(FolioScene scene, bool closed)
    {
        var path = new FreeformPath([new PathFigure([new PathNode(new ShapePoint(0, 0)), new PathNode(new ShapePoint(1, 0)), new PathNode(new ShapePoint(0.5, 1))]) { Closed = closed }]);
        var objects = scene.Services.GetRequiredService<IFolioObjectEditing>();
        objects.Insert(scene.Editor, new ObjectInsertion(new FreeformObject { Id = "poly", Path = path }, new DocumentSize(Twip.FromPoints(80), Twip.FromPoints(60)), ObjectAnchorKind.Paragraph, WrapMode.Through));
        var id = scene.Editor.SelectedObjectId!;
        objects.Change(scene.Editor, item =>
        {
            item.Anchor = new PageAnchor(1);
            item.Placement = new ObjectPlacement(Twip.FromPoints(100), Twip.FromPoints(100)) { Horizontal = HorizontalRelation.Page, Vertical = VerticalRelation.Page };
        });
        return id;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task A_connector_starting_inside_a_closed_polygon_is_glued_to_it(bool closed) => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene();
        var polygon = Polygon(scene, closed);
        _ = scene.Editor.Layout;
        var line = new FreeformPath([new PathFigure([new PathNode(new ShapePoint(140, 130)), new PathNode(new ShapePoint(400, 400))])]);

        Assert.True(scene.Services.GetRequiredService<IFolioDrawingPlacement>().Place(scene.Editor,
            new DrawnSketch(0, DrawingTool.Connector, false, new SketchResult(line, false)), ConnectorKind.Straight));

        var connector = scene.Document.Objects.All.Select(item => item.Content).OfType<EmbeddedContent>().Select(content => content.Value).OfType<ConnectorObject>().Single();
        Assert.Equal(closed ? polygon : null, connector.Start.ObjectId);
    }, CancellationToken.None);
}
