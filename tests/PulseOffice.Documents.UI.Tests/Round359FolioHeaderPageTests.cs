using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.UI.Canvas;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class Round359FolioHeaderPageTests
{
    [Fact]
    public Task The_page_of_a_caret_in_a_header_is_the_page_whose_header_was_entered() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene(document => document.Body.Replace(
        [
            new ParagraphBlock("p1", new TextParagraph("uno")),
            new ParagraphBlock("p2", new TextParagraph("due") { PageBreakBefore = true }),
        ]));

        scene.View.AddRegion(new RegionOffer(1, true, default));
        scene.Type("Allegato");

        Assert.Equal(2, scene.Services.GetRequiredService<IFolioPageJump>().PageOf(scene.Editor, scene.Editor.Caret));
    }, CancellationToken.None);
}
