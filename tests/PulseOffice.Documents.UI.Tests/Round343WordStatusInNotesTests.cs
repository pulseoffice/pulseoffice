using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Documents.Annotations;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.UI.Editing;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class Round343WordStatusInNotesTests
{
    [Fact]
    public Task The_status_bar_keeps_the_document_word_count_while_the_caret_is_in_a_note() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene();
        scene.Type("uno due tre quattro");
        scene.Editor.Insert((documents, at) => documents.InsertNote(scene.Document, scene.History, at, NoteKind.Footnote, string.Empty), "insert-note");
        var note = scene.Document.Notes.All.Single().Content.Blocks.OfType<ParagraphBlock>().First();
        scene.Editor.Select(new DocumentPosition(note.Id, 0), new DocumentPosition(note.Id, 0));
        scene.Type("nota");
        var status = scene.Services.GetRequiredService<IFolioWordStatus>();

        status.Update();

        Assert.Contains("4", status.Segment.Text, StringComparison.Ordinal);
    }, CancellationToken.None);
}
