using Avalonia;
using PulseOffice.Documents.Blocks;
using PulseOffice.UI.Controls.Services;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class FolioDropAimTests
{
    [Fact]
    public Task A_drop_places_the_caret_under_the_pointer() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene(document => document.Body.Replace(
            [.. Enumerable.Range(0, 40).Select(index => (Block)new ParagraphBlock(document.NextId("p"), "Riga " + index))]));
        var first = scene.Document.Body.Blocks[0].Id;
        scene.Editor.PlaceCaret(new PulseOffice.Documents.Editing.DocumentPosition(first, 0), false);

        ((IDropPointTarget)scene.View).AimDrop(new Point(450, 500));

        Assert.NotEqual(first, scene.Editor.Caret.ParagraphId);
    }, CancellationToken.None);
}
