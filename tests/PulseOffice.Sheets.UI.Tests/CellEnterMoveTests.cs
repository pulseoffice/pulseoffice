using PulseOffice.Settings;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class CellEnterMoveTests
{
    [Theory]
    [InlineData(EnterMoveDirection.Down, false, true, false)]
    [InlineData(EnterMoveDirection.Down, true, true, true)]
    [InlineData(EnterMoveDirection.Up, false, true, true)]
    [InlineData(EnterMoveDirection.Right, false, false, false)]
    [InlineData(EnterMoveDirection.Left, false, false, true)]
    [InlineData(EnterMoveDirection.Left, true, false, false)]
    public void Each_direction_maps_to_a_step_and_shift_reverses_it(EnterMoveDirection direction, bool shift, bool byRow, bool backwards) =>
        Assert.Equal(new EnterStep(byRow, backwards), EnterStep.Of(direction, shift));

    [Fact]
    public void None_does_not_move() => Assert.Null(EnterStep.Of(EnterMoveDirection.None, true));

    [Fact]
    public void The_setting_defaults_to_down_and_offers_five_choices()
    {
        var setting = Assert.Single(new LedgerEntrySettings().GetSettings(), definition => definition.Key == "ledger.entry.enterMove");
        Assert.Equal("down", setting.DefaultValue);
        Assert.Equal(["down", "right", "up", "left", "none"], setting.Choices.Select(choice => choice.Value));
    }
}
