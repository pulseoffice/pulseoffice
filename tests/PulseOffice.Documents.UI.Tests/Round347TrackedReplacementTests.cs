using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class Round347TrackedReplacementTests
{
    [Fact]
    public Task Typing_over_a_bold_word_with_tracking_on_keeps_it_bold() => FolioScene.Session.Dispatch(() =>
    {
        var content = new TextParagraph("Testo") { Runs = [new TextRun("Testo") { Bold = true }] };
        var scene = new FolioScene(document => document.Body.Replace([new ParagraphBlock("uno", content)]));
        scene.Document.Changes.IsRecording = true;
        scene.Editor.Select(new DocumentPosition("uno", 0), new DocumentPosition("uno", 5));

        scene.Editor.Type("Nuovo");

        var runs = scene.Document.Body.Blocks.OfType<ParagraphBlock>().Single().Content.Runs;
        Assert.True(Assert.Single(runs, run => run.Text.Contains("Nuovo", StringComparison.Ordinal)).Bold);
    }, CancellationToken.None);
}
