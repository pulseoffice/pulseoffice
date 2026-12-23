using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Documents.Annotations;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.UI.Commands;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class Round367WordCountNotesTests
{
    [Fact]
    public Task The_count_is_the_body_wherever_the_caret_is_and_adds_notes_once() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene();
        scene.Type("Uno due tre.");
        scene.Editor.Insert((editor, at) => editor.InsertNote(scene.Document, scene.History, at, NoteKind.Footnote, "quattro cinque sei sette"), "note");
        var note = scene.Document.Notes.All.Single().Content.Blocks.OfType<ParagraphBlock>().First();
        scene.Editor.Select(new DocumentPosition(note.Id, 0), new DocumentPosition(note.Id, 0));
        var count = scene.Services.GetRequiredService<IFolioWordCount>();

        Assert.Equal(3, count.Count(scene.Editor, false).Whole.Words);
        Assert.Equal(7, count.Count(scene.Editor, true).Whole.Words);
    }, CancellationToken.None);
}
