using Avalonia;
using PulseOffice.Text.Rich;
using PulseOffice.Text.Rich.Bidi;
using PulseOffice.UI.Controls.Text.Rich;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class RightToLeftHighlightTests
{
    private sealed class PlainTheme : ITextTheme
    {
        public uint Resolve(ColorRole role) => 0xFF000000;

        public string MajorFont => "Inter";

        public string MinorFont => "Inter";
    }

    private Rect Word(TextDirection direction)
    {
        var segment = new TextFrameComposer(new ListLabels()).Compose(
            new RichText(PlaceholderRole.Body, [new TextParagraph("abc defg") { Direction = direction }]), new Rect(0, 0, 20000, 8000), new PlainTheme(), new TextFields(), 1.0).Lines[0].Segments[0];
        return segment.Text.SafeHighlight(new Point(0, 0), 0, 3)!.Bounds;
    }

    [Fact]
    public Task Highlights_of_a_right_to_left_paragraph_follow_its_right_aligned_text() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var left = Word(TextDirection.LeftToRight);
        var right = Word(TextDirection.RightToLeft);

        Assert.True(right.X > left.X + 1000, $"{left} {right}");
    }, CancellationToken.None);
}
