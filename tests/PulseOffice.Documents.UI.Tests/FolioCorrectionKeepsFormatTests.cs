using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Styles;
using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Text.Spelling;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class FolioCorrectionKeepsFormatTests
{
    private static readonly CharacterProperties Courier = new() { Font = "Courier New", FontSize = 30 };

    [Fact]
    public Task Capitalising_the_first_word_after_enter_keeps_the_carried_font() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene(configure: services => services.AddSingleton<IAutoCorrect, CapitalisingCorrector>());
        scene.Editor.Format(Courier);
        scene.Type("one.");
        scene.Editor.SplitParagraph();
        scene.TypeKeystrokes("next ");

        Assert.Equal("Next ", scene.Paragraphs[^1]);
        AssertAllCourier(scene);
    }, CancellationToken.None);

    [Fact]
    public Task A_replacement_keeps_the_format_of_the_word_it_replaces() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene();
        scene.Editor.Format(Courier);
        scene.TypeKeystrokes("Teh teh ");

        Assert.Equal("Teh the ", scene.Paragraphs[^1]);
        AssertAllCourier(scene);
    }, CancellationToken.None);

    private static void AssertAllCourier(FolioScene scene)
    {
        var paragraph = scene.Document.Body.Blocks.OfType<ParagraphBlock>().Last();
        Assert.All(paragraph.Content.Runs.Where(run => run.Text.Length > 0), run => Assert.Equal("Courier New", run.Font));
    }

    private sealed class CapitalisingCorrector : IAutoCorrect
    {
        public string Apply(string text, AutoCorrectOptions options) =>
            text.Length > 0 && char.IsLower(text[0]) ? char.ToUpperInvariant(text[0]) + text[1..] : text;
    }
}
