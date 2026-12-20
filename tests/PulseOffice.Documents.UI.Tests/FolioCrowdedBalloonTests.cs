using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Documents.UI.Canvas;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class FolioCrowdedBalloonTests
{
    [Fact]
    public Task On_a_crowded_page_the_current_comment_balloon_expands_while_the_others_stay_folded() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene();
        scene.Type("Commented");
        scene.Editor.SelectAll();
        var body = string.Concat(Enumerable.Repeat("long reply text ", 120));
        for (var index = 0; index < 8; index++)
            scene.Editor.Apply((documents, range) => documents.AddComment(scene.Document, scene.History, range, "Carla", DateTimeOffset.Now, body), scene.Editor.Selection);
        var margin = scene.Services.GetRequiredService<IFolioCommentMargin>();
        var page = scene.Editor.Layout.Pages[0];
        var sheet = margin.Sheet(scene.Document);
        var folded = margin.Place(scene.Document, sheet, page);
        var current = folded[0].Anchor.Comment.Id;
        var expanded = margin.Place(scene.Document, sheet, page, current);
        Assert.True(expanded[0].Bounds.Height > folded[0].Bounds.Height * 2);
        Assert.Equal(folded[1].Bounds.Height, expanded[1].Bounds.Height, 3);
    }, CancellationToken.None);
}
