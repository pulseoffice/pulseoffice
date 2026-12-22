using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class Round355RevealAfterPasteTests
{
    [Fact]
    public Task A_long_insertion_scrolls_the_view_to_the_caret_once_the_pages_exist() => FolioScene.RunAsync(() =>
    {
        var scene = new FolioScene();

        scene.Editor.Type(string.Join('\n', Enumerable.Repeat("Riga di testo incollata.", 150)));
        Dispatcher.UIThread.RunJobs();
        scene.Window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();

        var scroll = scene.View.GetVisualDescendants().OfType<ScrollViewer>().MaxBy(viewer => viewer.Extent.Height)!;
        Assert.True(scroll.Offset.Y > 0, $"offset {scroll.Offset.Y}, extent {scroll.Extent.Height}");
        return Task.CompletedTask;
    });
}
