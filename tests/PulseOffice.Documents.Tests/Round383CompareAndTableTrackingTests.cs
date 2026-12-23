using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Document.Commands;
using PulseOffice.Documents.Annotations;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Revisions;
using PulseOffice.Foundation.Units;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Documents.Tests;

public sealed class Round383CompareAndTableTrackingTests
{
    private readonly ServiceProvider _services = new ServiceCollection().AddDocumentsModel().BuildServiceProvider();
    private readonly RevisionSignature _bruno = new("Bruno", DateTimeOffset.UnixEpoch);

    private TextDocument Document(params Block[] blocks)
    {
        var document = _services.GetRequiredService<ITextDocumentFactory>().Create();
        document.Body.Replace(blocks);
        return document;
    }

    private static ParagraphBlock Plain(string id, string text) => new(id, text);

    [Fact]
    public void A_new_paragraph_before_an_edited_one_is_one_insertion_and_the_edit_stays_word_level()
    {
        var original = Document(Plain("o1", "The quick brown fox jumps over the lazy dog."), Plain("o2", "Second paragraph stays the same."));
        var current = Document(Plain("n0", "A completely new opening paragraph."), Plain("n1", "The quick red fox jumps over the lazy dog."), Plain("n2", "Second paragraph stays the same."));

        var count = _services.GetRequiredService<IDocumentComparison>().Compare(current, original, new UndoStack(), _bruno);

        Assert.Equal(3, count);
        var deletion = Assert.Single(current.Changes.All.OfType<Deletion>());
        Assert.Equal("brown", Assert.IsType<ParagraphBlock>(deletion.Removed.Blocks.Single()).Text);
    }

    [Fact]
    public void A_paragraph_made_bold_is_a_format_change()
    {
        var original = Document(Plain("o1", "Bold me later."));
        var current = Document(new ParagraphBlock("n1", new TextParagraph(string.Empty).WithRuns([new TextRun("Bold me later.") { Bold = true }])));

        _services.GetRequiredService<IDocumentComparison>().Compare(current, original, new UndoStack(), _bruno);

        var change = Assert.Single(current.Changes.All);
        Assert.False(Assert.IsType<FormatChange>(change).PreviousRuns.Single().Bold);
    }

    [Fact]
    public void Table_structure_under_recording_is_tracked_and_reject_restores_it()
    {
        var table = new TableBlock("t", [new TableRow([Cell("a", "one"), Cell("b", "two")])], [new Twip(1440), new Twip(1440)]);
        var document = Document(table, Plain("end", string.Empty));
        var history = new UndoStack();
        var tables = _services.GetRequiredService<ITableEditing>();
        var resolver = _services.GetRequiredService<IRevisionResolver>();
        document.Changes.IsRecording = true;

        tables.InsertRow(document, history, tables.Locate(document, "a")!, true);
        tables.DeleteColumn(document, history, tables.Locate(document, "b")!);

        Assert.Equal(2, table.Rows.Count);
        Assert.IsType<Insertion>(document.Changes.Find(table.Rows[1].ChangeId!));
        Assert.Equal(2, table.Rows[0].Cells.Count);
        Assert.IsType<Deletion>(document.Changes.Find(table.Rows[0].Cells[1].ChangeId!));

        resolver.ResolveAll(document, history, RevisionVerdict.Reject);

        Assert.Single(table.Rows);
        Assert.Equal("two", Assert.IsType<ParagraphBlock>(table.Rows[0].Cells[1].Content.Blocks.Single()).Text);
        Assert.Null(table.Rows[0].Cells[1].ChangeId);
        Assert.Empty(document.Changes.All);
    }

    [Fact]
    public void Deleting_a_column_drops_the_changes_of_its_cells()
    {
        var table = new TableBlock("t", [new TableRow([Cell("a", "one"), Cell("b", "two")])], [new Twip(1440), new Twip(1440)]);
        var document = Document(table, Plain("end", string.Empty));
        var history = new UndoStack();
        document.Changes.IsRecording = true;
        _services.GetRequiredService<IDocumentEditor>().InsertText(document, history, new DocumentPosition("b", 3), "added");
        document.Changes.IsRecording = false;

        var tables = _services.GetRequiredService<ITableEditing>();
        tables.DeleteColumn(document, history, tables.Locate(document, "b")!);

        Assert.Empty(document.Changes.All);
    }

    private static TableCell Cell(string id, string text) => new(new BlockContainer([new ParagraphBlock(id, text)]));
}
