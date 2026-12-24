using PulseOffice.Documents.Annotations;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Marks;
using Xunit;

namespace PulseOffice.Documents.Tests;

public sealed class Round416NoteDeletionTests
{
    [Fact]
    public void Deleting_past_the_end_of_a_paragraph_takes_the_note_at_its_end()
    {
        var f = new Fixture();
        f.Type("word");
        f.Editor.SplitParagraph(f.Document, f.History, f.At(0, 4));
        f.Editor.InsertNote(f.Document, f.History, f.At(0, 4), NoteKind.Footnote, "note text");
        var before = f.Snapshot();

        f.Editor.Delete(f.Document, f.History, new DocumentRange(f.At(0, 1), f.At(1, 0)));

        Assert.Empty(f.Document.Notes.All);
        Assert.Empty(f.First.Marks.OfType<NoteMark>());
        Assert.Equal("w", f.First.Content.Text);
        f.History.Undo();
        Assert.Equal(before, f.Snapshot());
    }

    [Fact]
    public void Replacing_a_word_before_a_note_keeps_the_note()
    {
        var f = new Fixture();
        f.Type("word");
        f.Editor.InsertNote(f.Document, f.History, f.At(0, 4), NoteKind.Footnote, "note text");

        f.Editor.Delete(f.Document, f.History, new DocumentRange(f.At(0, 1), f.At(0, 4)));

        Assert.Single(f.Document.Notes.All);
    }
}
