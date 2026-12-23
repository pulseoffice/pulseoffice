using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Marks;
using PulseOffice.Documents.UI.Indexes;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class Round395IndexEntryPanelTests
{
    [Fact]
    public Task Marking_all_occurrences_marks_every_whole_word_in_one_step() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene();
        scene.Type("Mela e Mela, Melanzana");
        var id = scene.Editor.Caret.ParagraphId;
        scene.Editor.Select(new DocumentPosition(id, 0), new DocumentPosition(id, 4));

        Assert.True(scene.Services.GetRequiredService<IFolioIndexEntries>().Insert(scene.Editor, FolioIndexEntries.Alphabetical, "Mela", string.Empty,
            new FolioIndexEntryOptions { AllOccurrences = true, MainEntry = true }));

        var marks = scene.Document.Body.Blocks.OfType<ParagraphBlock>().SelectMany(paragraph => paragraph.Marks).OfType<IndexEntryMark>().ToList();
        Assert.Equal([0, 7], marks.Select(mark => mark.Offset).Order());
        Assert.All(marks, mark => Assert.True(mark.MainEntry));
        scene.History.Undo();
        Assert.Empty(scene.Document.Body.Blocks.OfType<ParagraphBlock>().SelectMany(paragraph => paragraph.Marks).OfType<IndexEntryMark>());
    }, CancellationToken.None);
}
