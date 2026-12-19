using System.Globalization;
using Avalonia;
using Avalonia.Media;
using PulseOffice.Text.Rich;
using PulseOffice.UI.Controls.Text.Rich;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class MongolianMirrorTests
{
    private readonly TextLineMirror _mirror = new();

    private static TypesetLine Empty() => new([], null, 0, 0, 0, 0, new TextParagraph(string.Empty));

    [Fact]
    public void Each_column_is_mirrored_on_its_own()
    {
        var composed = new ComposedTextFrame(new TextFrameArea(new Rect(0, 0, 200, 100), 1), [Empty(), Empty(), Empty(), Empty()], [0, 10, 0, 10])
        {
            Shifts = [0, 0, 100, 100],
        };

        Assert.Equal([10.0, 0, 10, 0], _mirror.Columns(composed).Tops);
    }

    [Fact]
    public Task The_list_label_follows_the_first_segment_of_a_mirrored_band() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        FormattedText Text(string content) => new(content, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Typeface.Default, 12, Brushes.Black);
        var first = new TypesetSegment(Text("a"), 0, 0, 0, 1);
        var second = new TypesetSegment(Text("b"), 0, first.Text.Height, 1, 2);
        var line = new TypesetLine([first, second], Text("1."), 0, 0, 0, 0, new TextParagraph("ab"));

        var band = _mirror.Bands([line])[0];

        Assert.Equal(band.Segments[0].Y, band.LabelY, 3);
        Assert.True(band.LabelY > 0);
    }, CancellationToken.None);
}
