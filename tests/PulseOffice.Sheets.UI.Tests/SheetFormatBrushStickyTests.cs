using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class SheetFormatBrushStickyTests
{
    [Fact]
    public void A_sticky_brush_paints_every_selection_until_disarmed()
    {
        var brush = new SheetFormatBrush();
        var painted = 0;
        var cancelled = 0;
        brush.Arm(() => painted++, () => cancelled++, sticky: true);

        brush.SelectionEnded();
        brush.SelectionEnded();
        Assert.Equal(2, painted);
        Assert.True(brush.IsArmed);

        brush.Disarm();
        Assert.False(brush.IsArmed);
        Assert.Equal(1, cancelled);

        brush.Arm(() => painted++, () => cancelled++);
        brush.SelectionEnded();
        brush.SelectionEnded();
        Assert.Equal(3, painted);
    }
}
