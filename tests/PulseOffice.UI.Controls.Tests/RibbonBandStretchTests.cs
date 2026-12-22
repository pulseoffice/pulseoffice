using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Ribbon;
using PulseOffice.Testing;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class RibbonBandStretchTests
{
    private static UiThreadSession Session => MacroEventsViewTests.Session;

    private static RibbonBandPanel Panel() => new(new RibbonBandLayout(), new RibbonBandSpec(1, 7, 16.0 / 9.0), 2);

    [Fact]
    public Task A_narrowed_gallery_spreads_the_leftover_width_over_its_tiles() => Session.Dispatch(() =>
    {
        var panel = Panel();
        for (var i = 0; i < 4; i++) panel.Narrow();
        var before = panel.Metrics(90);

        Assert.True(panel.Stretch(150));

        var after = panel.Metrics(90);
        Assert.Equal(before.Columns, after.Columns);
        Assert.InRange(after.Width, before.Width + 150 - after.Columns, before.Width + 150);
        Assert.Equal(Math.Floor(after.TileWidth - before.TileWidth), after.TileWidth - before.TileWidth, 3);
    }, CancellationToken.None);

    [Fact]
    public Task A_gallery_at_full_width_does_not_stretch_and_narrowing_drops_the_stretch() => Session.Dispatch(() =>
    {
        var panel = Panel();
        Assert.False(panel.Stretch(150));

        panel.Narrow();
        var narrowed = panel.Metrics(90);
        panel.Stretch(80);
        panel.Narrow();
        panel.WidenOne();

        Assert.Equal(narrowed.Width, panel.Metrics(90).Width, 3);
    }, CancellationToken.None);
}
