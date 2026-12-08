using PulseOffice.Document.Commands;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Fields;
using PulseOffice.Documents.Marks;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Documents.Tests;

public sealed class BookmarkEditingTests
{
    private readonly Fixture _f = new();
    private readonly BookmarkEditing _editing;
    private readonly UndoStack _history = new();

    public BookmarkEditingTests()
    {
        _editing = new BookmarkEditing(_f.Stories, new FieldRunRewriter(), _f.Bookmarks);
        var target = new ParagraphBlock("a", "Target") { Marks = [new BookmarkMark(0, "Old", MarkEdge.Start), new BookmarkMark(6, "Old", MarkEdge.End)] };
        var referrer = new ParagraphBlock("b", new TextParagraph("Target link")
        {
            Runs = [new TextRun("Target") { Field = TextFieldKind.Reference, FieldArgument = "Old" }, new TextRun(" link") { Hyperlink = "#Old" }],
        });
        _f.Document.Body.Replace([target, referrer]);
    }

    [Fact]
    public void Renaming_moves_marks_references_and_links_and_undoes_in_one_step()
    {
        Assert.NotNull(_editing.Rename(_f.Document, _history, "Old", "New"));

        Assert.Equal(["New"], _f.Bookmarks.Bookmarks(_f.Document).Select(bookmark => bookmark.Name));
        var runs = _f.Stories.Find(_f.Document, "b").Paragraph.Content.Runs;
        Assert.Equal("New", runs[0].FieldArgument);
        Assert.Equal("#New", runs[1].Hyperlink);

        _history.Undo();
        Assert.Equal(["Old"], _f.Bookmarks.Bookmarks(_f.Document).Select(bookmark => bookmark.Name));
        Assert.Equal("Old", _f.Stories.Find(_f.Document, "b").Paragraph.Content.Runs[0].FieldArgument);
    }

    [Fact]
    public void Renaming_refuses_an_empty_or_taken_name()
    {
        _f.Stories.Find(_f.Document, "b").Paragraph.State = _f.Stories.Find(_f.Document, "b").Paragraph.State with { Marks = [new BookmarkMark(0, "Other", MarkEdge.Point)] };

        Assert.Equal(BookmarkNameProblem.Empty, _editing.CheckRename(_f.Document, "Old", " "));
        Assert.Equal(BookmarkNameProblem.Taken, _editing.CheckRename(_f.Document, "Old", "Other"));
        Assert.Equal(BookmarkNameProblem.Missing, _editing.CheckRename(_f.Document, "Gone", "X"));
        Assert.Null(_editing.Rename(_f.Document, _history, "Old", "Other"));
    }

    [Fact]
    public void Deleting_removes_both_edges_keeps_the_references_and_undoes()
    {
        Assert.Equal(["b"], _editing.Referrers(_f.Document, "Old"));
        Assert.NotNull(_editing.Delete(_f.Document, _history, "Old"));

        Assert.Empty(_f.Bookmarks.Bookmarks(_f.Document));
        Assert.Equal("Old", _f.Stories.Find(_f.Document, "b").Paragraph.Content.Runs[0].FieldArgument);

        _history.Undo();
        Assert.Single(_f.Bookmarks.Bookmarks(_f.Document));
    }
}
