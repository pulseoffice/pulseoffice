using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.UI.Editing;
using TextParagraph = PulseOffice.Text.Rich.TextParagraph;
using TextRun = PulseOffice.Text.Rich.TextRun;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class FolioRegionEntryTests
{
    private static FolioScene FirstPageScene() => new(document =>
    {
        var style = document.Styles.Page.All.First();
        style.Header.Enabled = true;
        style.Header.Default.Replace([new ParagraphBlock(document.NextId("p"), new TextParagraph("Default") { Runs = [new TextRun("Default")] })]);
        style.FirstPageDifferent = true;
        style.Header.First = new BlockContainer();
        document.Body.Replace([
            new ParagraphBlock(document.NextId("p"), new TextParagraph("one") { Runs = [new TextRun("one")] }),
            new ParagraphBlock(document.NextId("p"), new TextParagraph("two") { Runs = [new TextRun("two")], PageBreakBefore = true }),
        ]);
    });

    [Fact]
    public Task Entering_an_empty_first_page_header_puts_the_caret_in_that_variant() => FolioScene.Session.Dispatch(() =>
    {
        var scene = FirstPageScene();

        Assert.True(scene.Services.GetRequiredService<IFolioRegionEntry>().Enter(scene.Editor, 0, true));
        scene.Type("X");

        Assert.Equal("X", Assert.Single(scene.Document.Styles.Page.All.First().Header.First!.Blocks.OfType<ParagraphBlock>()).Text);
        Assert.Equal(["one", "two"], scene.Paragraphs);
    }, CancellationToken.None);

    [Fact]
    public Task Entering_the_header_of_the_second_page_uses_the_default_variant() => FolioScene.Session.Dispatch(() =>
    {
        var scene = FirstPageScene();

        Assert.True(scene.Services.GetRequiredService<IFolioRegionEntry>().Enter(scene.Editor, 1, true));

        Assert.Equal(scene.Document.Styles.Page.All.First().Header.Default.Blocks[0].Id, scene.Editor.Caret.ParagraphId);
    }, CancellationToken.None);
}
