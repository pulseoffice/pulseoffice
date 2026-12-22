using PulseOffice.Documents.Annotations;
using PulseOffice.Documents.Editing;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class Round361FolioNoteSelectionTests
{
    [Fact]
    public Task A_footnote_inserted_over_a_selection_keeps_the_selected_text() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene();
        scene.Type("Prova parola");
        var paragraph = scene.Editor.Caret.ParagraphId;
        scene.Editor.Select(new DocumentPosition(paragraph, 12), new DocumentPosition(paragraph, 6));

        Assert.True(scene.Editor.InsertAfterSelection((documents, at) => documents.InsertNote(scene.Document, scene.History, at, NoteKind.Footnote, string.Empty), "insert-note"));

        Assert.StartsWith("Prova parola", scene.Paragraphs[0], StringComparison.Ordinal);
        Assert.Single(scene.Document.Notes.All);
    }, CancellationToken.None);
}
