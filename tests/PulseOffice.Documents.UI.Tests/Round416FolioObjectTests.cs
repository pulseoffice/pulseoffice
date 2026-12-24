using Avalonia.Input;
using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Documents.Annotations;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Layout.Tree;
using PulseOffice.Documents.Objects;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.Foundation.Units;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class Round416FolioObjectTests
{
    private static void Headed(TextDocument document)
    {
        var style = document.Styles.Page.Find(document.InitialPageStyle)!;
        style.Header.Enabled = true;
        style.Header.Default.Replace([new ParagraphBlock("h1", "Letterhead")]);
        document.Body.Add(new ParagraphBlock("b2", new PulseOffice.Text.Rich.TextParagraph("two") { PageBreakBefore = true }));
        document.Objects.Add(new AnchoredObject("logo", new ParagraphAnchor("h1"), new TextBoxContent(new BlockContainer()), new DocumentSize(Twip.FromPoints(40), Twip.FromPoints(10))) { Wrap = WrapMode.Through });
    }

    private static void Celled(TextDocument document)
    {
        document.Body.Add(new TableBlock("t", [new TableRow([new TableCell(new BlockContainer([new ParagraphBlock("c1", "one")])), new TableCell(new BlockContainer([new ParagraphBlock("c2", "two")]))])], [Twip.FromPoints(100), Twip.FromPoints(150)]));
        document.Objects.Add(new AnchoredObject("pic", new ParagraphAnchor("c2"), new TextBoxContent(new BlockContainer()), new DocumentSize(Twip.FromPoints(40), Twip.FromPoints(20))));
    }

    [Fact]
    public Task A_header_object_is_found_and_moved_on_the_page_it_was_chosen_on() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene(Headed);
        var hits = scene.Services.GetRequiredService<IFolioObjectHits>();
        var layout = scene.Editor.Layout;
        Assert.True(layout.Pages.Count > 1);

        scene.Editor.SelectObject("logo", 1);
        var box = hits.Find(layout, "logo", out var page, scene.Editor.ObjectPage)!;
        Assert.Equal(1, page);
        Assert.Same(box, hits.At(scene.Document, layout.Pages[1], box.Bounds.X + 5, box.Bounds.Y + 5));

        Assert.True(scene.Services.GetRequiredService<IFolioObjectMover>().Move(scene.Editor, "logo", new ObjectDrop(1, box.Bounds.X + 30, box.Bounds.Y + 2, 300, 400)));

        Assert.Equal(new ParagraphAnchor("h1"), scene.Document.Objects.Find("logo")!.Anchor);
        var moved = hits.Find(scene.Editor.Layout, "logo", out var shown, scene.Editor.ObjectPage)!;
        Assert.Equal(1, shown);
        Assert.Equal(box.Bounds.X + 30, moved.Bounds.X, 1);
        Assert.Equal(box.Bounds.Y + 2, moved.Bounds.Y, 1);
    }, CancellationToken.None);

    [Fact]
    public Task A_header_object_behind_the_body_leaves_body_clicks_to_the_text() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene(document =>
        {
            Headed(document);
            document.Objects.Find("logo")!.Size = new DocumentSize(Twip.FromPoints(300), Twip.FromPoints(500));
        });
        var hits = scene.Services.GetRequiredService<IFolioObjectHits>();
        var page = scene.Editor.Layout.Pages[0];
        var (x, y) = (page.Body.Body.X + 20, page.Body.Body.Y + 50);

        Assert.Null(hits.At(scene.Document, page, x, y));
        Assert.Equal("logo", hits.At(scene.Document, page, x, y, "h1")!.ObjectId);
    }, CancellationToken.None);

    [Fact]
    public Task Moving_and_anchoring_an_object_in_a_cell_keep_it_where_it_is_dropped() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene(Celled);
        var hits = scene.Services.GetRequiredService<IFolioObjectHits>();
        var mover = scene.Services.GetRequiredService<IFolioObjectMover>();
        scene.Editor.SelectObject("pic");
        var before = hits.Find(scene.Editor.Layout, "pic", out var page)!.Bounds;

        Assert.True(mover.Move(scene.Editor, "pic", new ObjectDrop(page, before.X + 25, before.Y, before.X + 30, before.Y + 5)));
        Assert.Equal(before.X + 25, hits.Find(scene.Editor.Layout, "pic", out _)!.Bounds.X, 1);

        Assert.True(mover.Reanchor(scene.Editor, "pic", ObjectAnchorKind.AsCharacter));
        var inline = hits.Find(scene.Editor.Layout, "pic", out _)!.Bounds;
        Assert.True(mover.Reanchor(scene.Editor, "pic", ObjectAnchorKind.Paragraph));
        Assert.Equal(inline.X, hits.Find(scene.Editor.Layout, "pic", out _)!.Bounds.X, 1);
    }, CancellationToken.None);

    [Fact]
    public Task An_object_inserted_in_a_cell_is_no_wider_than_the_cell() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene(Celled);
        scene.Editor.PlaceCaret(new DocumentPosition("c2", 0), false);
        var room = scene.Services.GetRequiredService<IFolioCaretRoom>();
        var cell = scene.Editor.Layout.Pages[0].Tables[0].Cells.Single(cell => cell.Column == 1).Bounds;

        var fitted = room.Fitted(scene.Editor, new DocumentSize(Twip.FromCentimeters(14), Twip.FromCentimeters(7)));

        Assert.InRange(fitted.Width.ToPoints(), 20, cell.Width);
        Assert.Equal(2, fitted.Width.Value / (double)fitted.Height.Value, 1);
    }, CancellationToken.None);

    [Fact]
    public Task Typing_over_everything_takes_the_note_at_the_end_and_a_chosen_word_leaves_it() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene();
        scene.Type("one two");
        var id = scene.Editor.Caret.ParagraphId;
        scene.Editor.Insert((documents, at) => documents.InsertNote(scene.Document, scene.History, at, NoteKind.Endnote, "note"), "insert-note");

        scene.Editor.SelectWord(new DocumentPosition(id, 5));
        scene.Type("2");
        Assert.Single(scene.Document.Notes.All);

        scene.Editor.PlaceCaret(new DocumentPosition(id, 0), false);
        scene.Editor.SelectAll();
        scene.Type("X");
        Assert.Empty(scene.Document.Notes.All);
        Assert.Equal("X", scene.Paragraphs[0]);

        scene.Press(Key.Z, RawInputModifiers.Control);
        Assert.Single(scene.Document.Notes.All);
    }, CancellationToken.None);
}
