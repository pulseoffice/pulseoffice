using Avalonia.Controls;
using PulseOffice.Shell;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class FullScreenModeTests(HeadlessDesktopSession headless)
{
    [Theory]
    [InlineData(WindowState.Maximized)]
    [InlineData(WindowState.Normal)]
    public Task Leaving_full_screen_returns_to_the_state_before_it(WindowState before) => headless.Session.Dispatch(() =>
    {
        var mode = new FullScreenMode();
        var window = new Window { WindowState = before };

        mode.Enter(window);
        Assert.True(mode.IsOn(window));
        Assert.True(mode.Leave(window));

        Assert.Equal(before, window.WindowState);
        Assert.False(mode.Leave(window));
    }, CancellationToken.None);
}
