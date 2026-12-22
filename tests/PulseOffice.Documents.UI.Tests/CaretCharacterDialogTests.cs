using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Styles;
using PulseOffice.Documents.UI.Commands;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class CaretCharacterDialogTests
{
    private sealed class Answer(CharacterChange change) : IFolioCharacterDialog
    {
        public Task<CharacterChange?> AskAsync(TextRun current, string sample, string titleKey, CancellationToken ct) => Task.FromResult<CharacterChange?>(change);
    }

    [Fact]
    public Task Spacing_position_and_scale_chosen_at_the_caret_apply_to_the_text_typed_next() => FolioScene.Session.Dispatch(async () =>
    {
        var scene = new FolioScene(document => document.Body.Replace([new ParagraphBlock("p", "ab")]));
        scene.Editor.PlaceCaret(new DocumentPosition("p", 2), false);
        var set = new CharacterProperties { LetterSpacing = 5, ScaleWidth = 120, Baseline = TextBaseline.Superscript, Kerning = false };
        var commands = new FolioDialogCommands(scene.Services.GetRequiredService<IActiveFolioContext>(), null!, new Answer(new CharacterChange(set, false, false)), null!, scene.Services.GetRequiredService<IDirectFormatting>(), null!);

        await commands.CharacterAsync(CancellationToken.None);
        scene.Editor.Type("c");

        var paragraph = scene.Document.Body.Blocks.OfType<ParagraphBlock>().Single();
        var typed = paragraph.Content.Runs[^1];
        Assert.EndsWith("c", typed.Text, StringComparison.Ordinal);
        Assert.Equal(5, typed.LetterSpacing);
        Assert.Equal(120, typed.ScaleWidth);
        Assert.Equal(TextBaseline.Superscript, typed.Baseline);
        Assert.Null(paragraph.Content.Runs[0].LetterSpacing);
    }, CancellationToken.None);
}
