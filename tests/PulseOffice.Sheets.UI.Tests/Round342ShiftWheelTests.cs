using Avalonia;
using Avalonia.Input;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class Round342ShiftWheelTests
{
    [Fact]
    public void Shift_turns_a_vertical_wheel_into_horizontal_scrolling() =>
        Assert.Equal(new Vector(-1, 0), SheetGridView.WheelDelta(new Vector(0, -1), KeyModifiers.Shift));

    [Fact]
    public void A_horizontal_delta_from_the_system_is_kept() =>
        Assert.Equal(new Vector(-1, 0), SheetGridView.WheelDelta(new Vector(-1, 0), KeyModifiers.Shift));
}
