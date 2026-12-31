using Avalonia;
using PulseOffice.Text.Rich;
using PulseOffice.UI.Controls.Text.Rich;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class SmallCapitalsTests
{
    private sealed class PlainTheme : ITextTheme
    {
        public uint Resolve(ColorRole role) => 0xFF000000;

        public string MajorFont => "Inter";

        public string MinorFont => "Inter";
    }

    private double Width(TextRun run) =>
        new TextFrameComposer(new ListLabels()).Compose(
            new RichText(PlaceholderRole.Body, [new TextParagraph(run.Text) { Runs = [run] }]), new Rect(0, 0, 20000, 8000), new PlainTheme(), new TextFields(), 1.0)
            .Lines[0].Segments[0].Text.WidthIncludingTrailingWhitespace;

    [Fact]
    public Task Small_capitals_draw_lowercase_letters_as_smaller_capitals() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var small = Width(new TextRun("abc") { SmallCaps = true });

        Assert.True(small < Width(new TextRun("ABC")));
        Assert.Equal(Width(new TextRun("ABC") { SmallCaps = true }), Width(new TextRun("ABC")), 3);
        Assert.Equal(Width(new TextRun("abc") { SmallCaps = true, Case = TextCase.Upper }), Width(new TextRun("ABC")), 3);
    }, CancellationToken.None);
}
