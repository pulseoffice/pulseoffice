using PulseOffice.UI.Controls;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class W22HeaderBandTests
{
    [Theory]
    [InlineData(1600, 1100, 1460, 1200d)]
    [InlineData(1300, 900, 1160, 916d)]
    [InlineData(1300, 700, 1000, 794d)]
    [InlineData(1100, 760, 960, null)]
    [InlineData(1600, 0, 0, null)]
    public Task The_heartbeat_fits_the_free_band_or_disappears(double width, double left, double right, double? start) =>
        MacroEventsViewTests.Session.Dispatch(
            () => Assert.Equal(start, new PulseHeaderBackdrop { FreeBand = new HeaderBand(left, right) }.BeatStart(width, 1)),
            CancellationToken.None);

    [Fact]
    public void The_last_ribbon_tab_narrows_the_band()
    {
        Assert.Equal(new HeaderBand(500, 900), new HeaderBand(300, 900).StartingAfter(500));
        Assert.Equal(new HeaderBand(300, 900), new HeaderBand(300, 900).StartingAfter(200));
    }
}
