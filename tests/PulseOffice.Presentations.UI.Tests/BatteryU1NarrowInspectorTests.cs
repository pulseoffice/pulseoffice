using Avalonia;
using Avalonia.Controls;
using PulseOffice.Testing;
using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class BatteryU1NarrowInspectorTests
{
    private static readonly UiThreadSession Session = UiThreadSession.StartNew(typeof(DeckHeadlessApp));

    [Fact]
    public Task The_motion_inspector_steps_aside_in_a_narrow_window() => Session.Dispatch(() =>
    {
        var inspector = new Border { Width = 240 };
        var columns = new DeckColumns(new Border { IsVisible = false }, new Border(), inspector, _ => { });

        columns.Measure(new Size(700, 500));
        Assert.False(inspector.IsVisible);
        columns.Measure(new Size(1400, 500));
        Assert.True(inspector.IsVisible);
        return Task.CompletedTask;
    }, CancellationToken.None);
}
