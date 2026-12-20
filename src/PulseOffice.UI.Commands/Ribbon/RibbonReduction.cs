namespace PulseOffice.UI.Commands;

public enum RibbonGroupLevel { Full, Medium, Condensed, Compact, Partial, Collapsed }

public sealed record RibbonGroupState(RibbonGroupLevel Level, int Visible, int Count, int Minimum)
{
    public static RibbonGroupState Initial(int count, int minimum) =>
        new(RibbonGroupLevel.Full, count, count, Math.Min(count, minimum));

    public bool ShrinksFirst { get; init; }

    public double MenuShare { get; init; }

    public bool CanTrim => Level is RibbonGroupLevel.Compact or RibbonGroupLevel.Partial && Visible > Minimum;
}

public sealed record RibbonReductionStep(int Index, RibbonGroupState State);

public interface IRibbonReductionPlanner
{
    RibbonReductionStep? Next(IReadOnlyList<RibbonGroupState> groups);
}

public sealed class RibbonReductionPlanner : IRibbonReductionPlanner
{
    public const int KeptBeforeCollapsing = 5;

    public RibbonReductionStep? Next(IReadOnlyList<RibbonGroupState> groups)
    {
        ArgumentNullException.ThrowIfNull(groups);

        return Shrink(groups, yielding: true)
            ?? Shrink(groups, yielding: false)
            ?? Collapse(groups, yielding: true)
            ?? Trim(groups, KeptBeforeCollapsing)
            ?? Collapse(groups, yielding: false);
    }

    private RibbonReductionStep? Shrink(IReadOnlyList<RibbonGroupState> groups, bool yielding) =>
        Promote(groups, RibbonGroupLevel.Full, RibbonGroupLevel.Medium, yielding)
            ?? Promote(groups, RibbonGroupLevel.Medium, RibbonGroupLevel.Condensed, yielding)
            ?? Promote(groups, RibbonGroupLevel.Condensed, RibbonGroupLevel.Compact, yielding);

    private RibbonReductionStep? Promote(
        IReadOnlyList<RibbonGroupState> groups, RibbonGroupLevel from, RibbonGroupLevel to, bool yielding)
    {
        for (var index = groups.Count - 1; index >= 0; index--)
            if (groups[index].Level == from && (!yielding || groups[index].ShrinksFirst))
                return new RibbonReductionStep(index, groups[index] with { Level = to });

        return null;
    }

    private RibbonReductionStep? Trim(IReadOnlyList<RibbonGroupState> groups, int kept)
    {
        var chosen = -1;

        for (var index = 0; index < groups.Count; index++)
            if (groups[index].CanTrim && groups[index].Visible > kept && (chosen < 0 || groups[index].Visible >= groups[chosen].Visible))
                chosen = index;

        return chosen < 0
            ? null
            : new RibbonReductionStep(chosen, groups[chosen] with
            {
                Level = RibbonGroupLevel.Partial,
                Visible = groups[chosen].Visible - 1,
            });
    }

    private RibbonReductionStep? Collapse(IReadOnlyList<RibbonGroupState> groups, bool yielding)
    {
        var chosen = -1;

        for (var index = groups.Count - 1; index >= 0; index--)
            if (groups[index].Level != RibbonGroupLevel.Collapsed && (!yielding || groups[index].ShrinksFirst)
                && (chosen < 0 || groups[index].MenuShare > groups[chosen].MenuShare))
                chosen = index;

        return chosen < 0 ? null : new RibbonReductionStep(chosen, groups[chosen] with { Level = RibbonGroupLevel.Collapsed });
    }
}
