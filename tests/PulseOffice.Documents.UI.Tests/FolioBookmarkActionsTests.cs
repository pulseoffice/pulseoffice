using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Fields;
using PulseOffice.Documents.Marks;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class FolioBookmarkActionsTests
{
    private static FolioScene Scene() => new(document => document.Body.Replace(
    [
        new ParagraphBlock("a", "Target") { Marks = [new BookmarkMark(0, "Mark", MarkEdge.Start), new BookmarkMark(6, "Mark", MarkEdge.End)] },
        new ParagraphBlock("b", new TextParagraph("Target")
        {
            Runs = [new TextRun("Target") { Field = TextFieldKind.Reference, FieldArgument = "Mark", Hyperlink = null }],
        }),
    ]), focus: false);

    [Fact]
    public Task Deleting_a_bookmark_turns_its_references_into_the_missing_marker_in_one_undo_step() => FolioScene.Session.Dispatch(() =>
    {
        var scene = Scene();
        var actions = scene.Services.GetRequiredService<IFolioBookmarkActions>();

        Assert.True(actions.Delete(scene.Editor, "Mark"));

        Assert.Empty(scene.Services.GetRequiredService<IBookmarkCatalog>().Bookmarks(scene.Document));
        var shown = scene.Services.GetRequiredService<IStoryCatalog>().Find(scene.Document, "b").Paragraph.Text;
        Assert.NotEqual("Target", shown);
        scene.History.Undo();
        Assert.Single(scene.Services.GetRequiredService<IBookmarkCatalog>().Bookmarks(scene.Document));
        Assert.Equal("Target", scene.Services.GetRequiredService<IStoryCatalog>().Find(scene.Document, "b").Paragraph.Text);
    }, CancellationToken.None);

    [Fact]
    public Task The_navigator_offers_go_rename_and_delete_on_a_bookmark_and_renames_it() => FolioScene.Session.Dispatch(() =>
    {
        var scene = Scene();
        var navigator = scene.Services.GetRequiredService<FolioNavigatorSource>();

        Assert.Equal(["go", "rename", "delete"], navigator.ItemActions("Bookmarks", "Mark").Select(action => action.Key));
        Assert.Empty(navigator.ItemActions("Headings", "a"));
        Assert.True(scene.Services.GetRequiredService<IFolioBookmarkActions>().Rename(scene.Editor, "Mark", "Renamed"));
        Assert.Equal("Renamed", scene.Services.GetRequiredService<IStoryCatalog>().Find(scene.Document, "b").Paragraph.Content.Runs[0].FieldArgument);
        Assert.False(scene.Services.GetRequiredService<IFolioBookmarkActions>().Rename(scene.Editor, "Renamed", " "));
    }, CancellationToken.None);

    [Fact]
    public Task A_caret_inside_a_hyperlink_opens_the_link_context_menu() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene(document => document.Body.Replace(
            [new ParagraphBlock("a", new TextParagraph("Link") { Runs = [new TextRun("Link") { Hyperlink = "https://example.org" }] })]), focus: false);
        scene.Editor.PlaceCaret(new DocumentPosition("a", 2), false);

        Assert.Equal(FolioContextMenus.LinkRoot, scene.Services.GetRequiredService<IFolioContextMenus>().RootFor(scene.Editor));
    }, CancellationToken.None);
}
