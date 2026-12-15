using Avalonia.Media;
using PulseOffice.UI.Controls.Loading;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class DocumentLoadingViewTests
{
    [Fact]
    public Task The_view_shows_the_stage_and_bar_and_cancels_once() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var view = new DocumentLoadingView("grande.odt", "Annulla", Colors.Blue);
        var cancels = 0;
        view.CancelRequested += (_, _) => cancels++;

        view.Show("Impaginazione", 1.4);
        view.Cancel();

        Assert.Equal("Impaginazione", view.StageText);
        Assert.Equal(1, view.Progress);
        Assert.True(view.IsCancelling);
        Assert.Equal(1, cancels);
    }, CancellationToken.None);
}
