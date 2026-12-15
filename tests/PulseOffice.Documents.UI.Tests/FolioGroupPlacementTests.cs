using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Documents.Layout.Tree;
using PulseOffice.Documents.Objects;
using PulseOffice.Documents.UI.Commands;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Foundation.Modules;
using PulseOffice.Foundation.Units;
using PulseOffice.UI.Commands;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class FolioGroupPlacementTests
{
    private static readonly CommandContext Context = new(ModuleKind.Documents, SelectionKind.None, DocumentState.DocumentOpen);

    private static void Run(FolioScene scene, string id) =>
        new FolioShapeCommands(scene.Services.GetRequiredService<IActiveFolioContext>(), new FolioShapeServices(
                scene.Services.GetRequiredService<IFolioObjectEditing>(), scene.Services.GetRequiredService<IObjectGrouping>(), scene.Services.GetRequiredService<IFolioObjectHits>(),
                null!, null!, null!, null!, null!, null!, null!))
            .GetCommands().Single(command => command.Id.Value == id).Execute(Context, CancellationToken.None).GetAwaiter().GetResult();

    private static string Shape(FolioScene scene, double x, double y, double degrees, string text)
    {
        var objects = scene.Services.GetRequiredService<IFolioObjectEditing>();
        objects.Insert(scene.Editor, new ObjectInsertion(new ShapeObject { Id = "s", Shape = ShapeKind.Rectangle }, new DocumentSize(Twip.FromPoints(80), Twip.FromPoints(40)), ObjectAnchorKind.Paragraph, WrapMode.Parallel));
        var id = scene.Editor.SelectedObjectId!;
        objects.Change(scene.Editor, item =>
        {
            item.Placement = new ObjectPlacement(Twip.FromPoints(x), Twip.FromPoints(y));
            item.RotationDegrees = degrees;
            var paragraph = (PulseOffice.Documents.Blocks.ParagraphBlock)item.Content.Story![0];
            paragraph.Content = new PulseOffice.Text.Rich.TextParagraph(text).WithRuns([new PulseOffice.Text.Rich.TextRun(text)]);
        });
        return id;
    }

    private static LayoutRect Laid(FolioScene scene, string id) => scene.Services.GetRequiredService<IFolioObjectHits>().Find(scene.Editor.Layout, id, out _)!.Bounds;

    [Fact]
    public Task Grouping_keeps_the_paragraph_anchor_and_the_laid_position_and_turns_member_text() => FolioScene.RunAsync(() =>
    {
        var scene = new FolioScene();
        scene.Type("Testo");
        var first = Shape(scene, 20, 10, 0, "uno");
        var second = Shape(scene, 140, 30, 90, "due");
        var anchor = scene.Document.Objects.Find(first)!.Anchor;
        var before = Laid(scene, first);
        scene.Editor.SelectObject(first);
        scene.Editor.ToggleObject(second);

        Run(scene, "folio.object.group");

        var group = Assert.Single(scene.Document.Objects.All);
        Assert.Equal(anchor, group.Anchor);
        var box = Laid(scene, group.Id);
        Assert.Equal(before.X, box.X, 1);
        Assert.Equal(before.Y, box.Y, 1);
        var laid = scene.Services.GetRequiredService<IFolioObjectHits>().Find(scene.Editor.Layout, group.Id, out _)!;
        var turned = Assert.Single(laid.Content.OfType<TurnedBox>());
        Assert.Equal(90, turned.RotationDegrees);
        Assert.Contains(laid.Content.OfType<LineBox>(), line => line.Left >= before.X && line.Left < before.Right);

        Run(scene, "folio.object.ungroup");

        Assert.All(scene.Document.Objects.All, item => Assert.Equal(anchor, item.Anchor));
        var back = scene.Document.Objects.All.Single(item => item.RotationDegrees == 0);
        Assert.Equal(before.X, Laid(scene, back.Id).X, 1);
        Assert.Equal(before.Y, Laid(scene, back.Id).Y, 1);
        return Task.CompletedTask;
    });
}
