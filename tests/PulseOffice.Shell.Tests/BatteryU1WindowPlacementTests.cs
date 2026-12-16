using Avalonia;
using Xunit;

namespace PulseOffice.Shell.Tests;

public sealed class BatteryU1WindowPlacementTests
{
    [Fact]
    public void A_new_window_keeps_its_bottom_above_the_taskbar()
    {
        var workArea = new PixelRect(0, 0, 1920, 1032);

        var placed = WorkAreaPlacement.Fit(workArea, 1.25, new Size(1400, 900), new PixelPoint(300, 400));

        var bottom = placed.Position.Y + (placed.Size.Height + 48) * 1.25;
        Assert.True(bottom <= workArea.Bottom, $"bottom {bottom}");
        Assert.True(placed.Position.Y >= 0);
    }
}
