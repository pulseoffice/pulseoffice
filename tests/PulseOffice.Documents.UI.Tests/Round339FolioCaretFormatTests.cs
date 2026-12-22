using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Styles;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.Text.Spelling;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class Round339FolioCaretFormatTests
{
    [Fact]
    public Task A_pending_format_does_not_come_back_when_the_caret_returns() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene();
        scene.Type("Uno due");
        scene.Editor.Toggle(CharacterToggle.Italic);
        scene.Editor.Move(CaretMotion.Left, false);
        scene.Editor.Move(CaretMotion.Right, false);
        Assert.False(scene.Editor.IsOn(CharacterToggle.Italic));
        scene.Type("W");

        var paragraph = scene.Document.Body.Blocks.OfType<ParagraphBlock>().First();
        Assert.DoesNotContain(paragraph.Content.Runs, run => run.Italic);
    }, CancellationToken.None);

    [Fact]
    public Task An_empty_paragraph_left_by_enter_keeps_the_size_of_the_text_it_was_split_from() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene();
        scene.Editor.Format(new CharacterProperties { FontSize = 24 });
        scene.Type("grande");
        scene.Editor.SplitParagraph();

        var empty = scene.Document.Body.Blocks.OfType<ParagraphBlock>().Last();
        Assert.Equal(24, Assert.Single(empty.Content.Runs).FontSize);
    }, CancellationToken.None);

    [Fact]
    public Task Automatic_corrections_follow_the_language_of_the_typed_text() => FolioScene.Session.Dispatch(() =>
    {
        var corrector = new LanguageRecorder();
        var scene = new FolioScene(configure: services => services.AddSingleton<IAutoCorrect>(corrector));
        scene.Editor.Format(new CharacterProperties { Language = "en-US" });
        scene.TypeKeystrokes("word ");

        Assert.Contains("en-US", corrector.Languages);
    }, CancellationToken.None);

    private sealed class LanguageRecorder : IAutoCorrect
    {
        public List<string?> Languages { get; } = [];

        public string Apply(string text, AutoCorrectOptions options)
        {
            Languages.Add(options.Language);
            return text;
        }
    }
}
