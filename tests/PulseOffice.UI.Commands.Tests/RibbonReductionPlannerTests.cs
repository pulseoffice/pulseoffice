using PulseOffice.UI.Commands;
using Xunit;

namespace PulseOffice.UI.Commands.Tests;

public sealed class RibbonReductionPlannerTests
{
    private readonly RibbonReductionPlanner _planner = new();

    [Fact]
    public void A_yielding_group_shrinks_and_collapses_before_any_other_group_is_trimmed()
    {
        var undo = RibbonGroupState.Initial(2, 2) with { ShrinksFirst = true };
        var font = RibbonGroupState.Initial(10, 2) with { Level = RibbonGroupLevel.Compact };

        var first = _planner.Next([undo, font])!;
        Assert.Equal((0, RibbonGroupLevel.Medium), (first.Index, first.State.Level));

        var compactUndo = undo with { Level = RibbonGroupLevel.Compact };
        var collapse = _planner.Next([compactUndo, font])!;
        Assert.Equal((0, RibbonGroupLevel.Collapsed), (collapse.Index, collapse.State.Level));

        var trim = _planner.Next([compactUndo with { Level = RibbonGroupLevel.Collapsed }, font])!;
        Assert.Equal((1, RibbonGroupLevel.Partial), (trim.Index, trim.State.Level));
    }

    [Fact]
    public void Menu_heavy_groups_collapse_before_command_groups()
    {
        var commands = RibbonGroupState.Initial(4, 2) with { Level = RibbonGroupLevel.Compact };
        var menus = RibbonGroupState.Initial(3, 2) with { Level = RibbonGroupLevel.Compact, MenuShare = 1 };

        Assert.Equal(0, _planner.Next([menus, commands])!.Index);
    }
}
