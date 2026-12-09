using System.Globalization;
using Avalonia.Media;
using PulseOffice.Testing;
using PulseOffice.UI.Controls.Text.Rich;
using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class GuiBatteryD12HighlightTests
{
    private static readonly UiThreadSession Session = UiThreadSession.StartNew(typeof(DeckHeadlessApp));

    [Fact]
    public Task Highlights_outside_the_text_or_on_right_to_left_lines_never_throw() => Session.Dispatch(() =>
    {
        const string content = "Testo di prova con parola errrata";
        var text = new FormattedText(content, CultureInfo.InvariantCulture, FlowDirection.RightToLeft, Typeface.Default, 12, null) { MaxTextWidth = 80 };

        for (var start = 0; start < content.Length + 4; start++)
            _ = text.SafeHighlight(default, start, 6);

        Assert.Null(text.SafeHighlight(default, 2, 0));
        Assert.Null(text.SafeHighlight(default, -1, 3));
        Assert.NotNull(text.SafeHighlight(default, 0, 5));
    }, CancellationToken.None);
}
