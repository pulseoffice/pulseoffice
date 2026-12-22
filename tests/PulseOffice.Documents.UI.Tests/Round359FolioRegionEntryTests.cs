using Avalonia;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.UI.Canvas;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class Round359FolioRegionEntryTests
{
    [Fact]
    public Task Adding_a_header_puts_the_caret_in_it() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene();
        scene.Type("Corpo");

        scene.View.AddRegion(new RegionOffer(0, true, default(Rect)));
        scene.Type("Allegato");

        var style = scene.Document.Styles.Page.Find(scene.Editor.Layout.Pages[0].StyleName)!;
        Assert.True(style.Header.Enabled);
        Assert.Equal("Corpo", scene.Paragraphs[0]);
        Assert.Contains(style.Header.Default.Blocks.OfType<ParagraphBlock>(), paragraph => paragraph.Text == "Allegato");
    }, CancellationToken.None);
}
