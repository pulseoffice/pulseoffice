using Avalonia.Headless;
using Avalonia.Input;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.UI.Editing;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class FolioSpokenPlaceTests
{
    [Fact]
    public Task A_move_to_another_line_or_a_selection_is_told_and_typing_is_not() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene(document => document.Body.Replace([new ParagraphBlock("a", "one"), new ParagraphBlock("b", "two")]));
        var place = new FolioSpokenPlace(new LinePerParagraph());

        Assert.True(place.HasMoved(scene.Editor));
        scene.Type("x");
        Assert.False(place.HasMoved(scene.Editor));
        scene.Press(Key.Right);
        Assert.False(place.HasMoved(scene.Editor));
        scene.Press(Key.Down);
        Assert.True(place.HasMoved(scene.Editor));
        scene.Press(Key.Left, RawInputModifiers.Shift);
        Assert.True(place.HasMoved(scene.Editor));
        return Task.CompletedTask;
    }, CancellationToken.None);

    private sealed class LinePerParagraph : IFolioCaretSpeech
    {
        public FolioCaretPlace? Place(FolioEditor editor) => new(1, 1, 1, 1);

        public FolioCaretAnnouncement Describe(FolioEditor editor) => new(string.Empty, string.Empty);
    }
}
