using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using PulseOffice.UI.Controls.Theming;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class Round357OpaqueToolTipTests
{
    [Fact]
    public Task A_tooltip_in_an_opaque_top_level_has_square_corners() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var tip = new ToolTip { CornerRadius = new CornerRadius(8), Content = "tip" };
        var window = new Window { Width = 200, Height = 100, Content = tip };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        new OpaquePopupSurfaces().Fit(window);

        if (window.ActualTransparencyLevel == WindowTransparencyLevel.None) Assert.Equal(default, tip.CornerRadius);
        window.Close();
        return Task.CompletedTask;
    }, CancellationToken.None);
}
