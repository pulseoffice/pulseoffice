using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Styles;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class FolioStickyBrushTests
{
    private static FormatSample BoldSample() => new(new CharacterProperties { Bold = true }, null, new ParagraphProperties(), null);

    private static bool BoldAt(FolioScene scene, int offset)
    {
        scene.Editor.Select(new DocumentPosition(Paragraph(scene).Id, offset), new DocumentPosition(Paragraph(scene).Id, offset + 1));
        return scene.Editor.IsOn(PulseOffice.Documents.UI.Editing.CharacterToggle.Bold);
    }

    private static ParagraphBlock Paragraph(FolioScene scene) => scene.Document.Body.Blocks.OfType<ParagraphBlock>().First();

    [Fact]
    public Task A_sticky_brush_paints_every_selection_until_disarmed() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene();
        scene.Type("uno due tre");
        var id = Paragraph(scene).Id;
        scene.Editor.Brush.Arm(BoldSample(), sticky: true);

        scene.Editor.Select(new DocumentPosition(id, 0), new DocumentPosition(id, 3));
        Assert.True(scene.Editor.Brush.Paint());
        scene.Editor.Select(new DocumentPosition(id, 8), new DocumentPosition(id, 11));
        Assert.True(scene.Editor.Brush.Paint());

        Assert.NotNull(scene.Editor.Brush.Sample);
        Assert.True(BoldAt(scene, 0));
        Assert.False(BoldAt(scene, 5));
        Assert.True(BoldAt(scene, 9));
        scene.Editor.Brush.Arm(null);
        Assert.False(scene.Editor.Brush.Sticky);
    }, CancellationToken.None);

    [Fact]
    public Task A_single_use_brush_disarms_after_painting() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene();
        scene.Type("uno due");
        var id = Paragraph(scene).Id;
        scene.Editor.Brush.Arm(BoldSample());
        scene.Editor.Select(new DocumentPosition(id, 0), new DocumentPosition(id, 3));

        Assert.True(scene.Editor.Brush.Paint());
        Assert.Null(scene.Editor.Brush.Sample);
    }, CancellationToken.None);
}
