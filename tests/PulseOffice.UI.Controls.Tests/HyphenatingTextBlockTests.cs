using Avalonia;
using PulseOffice.Testing;
using PulseOffice.UI.Controls.Text;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class HyphenatingTextBlockTests
{
    private static UiThreadSession Session => MacroEventsViewTests.Session;

    [Fact]
    public Task A_word_broken_at_a_soft_hyphen_shows_a_hyphen() => Session.Dispatch(() =>
    {
        var text = new HyphenatingTextBlock { FontSize = 12, TextWrapping = Avalonia.Media.TextWrapping.Wrap, Source = "tri­mes­tre evi­den­zia tri­mes­tre" };

        text.Measure(new Size(50, double.PositiveInfinity));

        Assert.DoesNotContain("\u00AD", text.Text ?? string.Empty, StringComparison.Ordinal);
        Assert.Contains("-\n", text.Text, StringComparison.Ordinal);
        return Task.CompletedTask;
    }, CancellationToken.None);
}
