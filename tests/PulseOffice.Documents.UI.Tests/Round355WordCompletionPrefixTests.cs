using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class Round355WordCompletionPrefixTests
{
    private static FolioScene Scene()
    {
        var scene = new FolioScene(document => document.Body.Replace(
        [
            new ParagraphBlock("uno", new TextParagraph("abcdefghijklmn")),
            new ParagraphBlock("due", new TextParagraph(string.Empty)),
        ]));
        scene.Editor.Select(new DocumentPosition("due", 0), new DocumentPosition("due", 0));
        return scene;
    }

    [Fact]
    public Task Letters_after_a_digit_are_not_a_completion_prefix() => FolioScene.RunAsync(() =>
    {
        var scene = Scene();

        scene.TypeKeystrokes("X9abcd");

        Assert.Equal("X9abcd", scene.Paragraphs[1]);
        return Task.CompletedTask;
    });

    [Fact]
    public Task An_all_capitals_prefix_gets_a_capitalised_completion() => FolioScene.RunAsync(() =>
    {
        var scene = Scene();

        scene.TypeKeystrokes("ABCD");

        Assert.Equal("ABCDEFGHIJKLMN", scene.Paragraphs[1]);
        return Task.CompletedTask;
    });
}
