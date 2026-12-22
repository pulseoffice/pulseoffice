using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class Round355ReplacementFormatTests
{
    [Fact]
    public Task Typing_over_a_bold_word_without_tracking_keeps_it_bold() => FolioScene.Session.Dispatch(() =>
    {
        var content = new TextParagraph("uno grassetto") { Runs = [new TextRun("uno "), new TextRun("grassetto") { Bold = true }] };
        var scene = new FolioScene(document => document.Body.Replace([new ParagraphBlock("uno", content)]));
        scene.Editor.Select(new DocumentPosition("uno", 4), new DocumentPosition("uno", 13));

        scene.Editor.Type("Nuovo");

        var runs = scene.Document.Body.Blocks.OfType<ParagraphBlock>().Single().Content.Runs;
        Assert.True(Assert.Single(runs, run => run.Text.Contains("Nuovo", StringComparison.Ordinal)).Bold);
    }, CancellationToken.None);
}
