using Avalonia;
using Avalonia.Controls;
using PulseOffice.UI.Commands;

namespace PulseOffice.UI.Controls.Ribbon;

public sealed class RibbonGroupsPanel(IRibbonReductionPlanner planner) : Panel
{
    private const double SeparatorYield = 0.8;

    private double _excess;

    public IEnumerable<RibbonGroupView> Groups => Children.OfType<RibbonGroupView>();

    protected override Size MeasureOverride(Size availableSize)
    {
        var groups = Groups.ToList();

        foreach (var group in groups) group.Reset();

        var width = MeasureChildren();
        var room = availableSize.Width + Squeezable();
        var taken = new List<(int Index, RibbonGroupState Before)>();

        while (width > room)
        {
            if (groups.Any(group => group.Narrow()))
            {
                width = MeasureChildren();
                continue;
            }

            if (planner.Next([.. groups.Select(group => group.State)]) is not { } step) break;

            taken.Add((step.Index, groups[step.Index].State));
            groups[step.Index].Apply(step.State);
            width = MeasureChildren();
        }

        width = GiveBack(groups, taken, width, room);

        _excess = double.IsInfinity(availableSize.Width) ? 0 : Math.Max(0, width - availableSize.Width);
        return new Size(Math.Min(width, availableSize.Width), DesiredHeight());
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var x = 0.0;
        var separators = Children.Count(child => child is not RibbonGroupView);

        foreach (var child in Children)
        {
            var saved = child is RibbonGroupView ? 0 : Math.Min(_excess / separators, child.DesiredSize.Width * SeparatorYield);
            child.Arrange(new Rect(x - saved / 2, 0, child.DesiredSize.Width, finalSize.Height));
            x += child.DesiredSize.Width - saved;
        }

        return finalSize;
    }

    private double GiveBack(List<RibbonGroupView> groups, List<(int Index, RibbonGroupState Before)> taken, double width, double available)
    {
        if (width > available) return width;
        for (var index = taken.Count - 1; index >= 0; index--)
        {
            var (group, before) = (groups[taken[index].Index], taken[index].Before);
            var reduced = group.State;
            group.Apply(before);
            var wider = MeasureChildren();
            if (wider <= available) width = wider;
            else
            {
                group.Apply(reduced);
                width = MeasureChildren();
            }
        }
        foreach (var group in groups)
            while (group.WidenOne())
            {
                var wider = MeasureChildren();
                if (wider <= available)
                {
                    width = wider;
                    continue;
                }
                group.Narrow();
                width = MeasureChildren();
                break;
            }
        return Stretched(groups, width, available);
    }

    private double Stretched(List<RibbonGroupView> groups, double width, double available)
    {
        var leftover = available - width;
        if (leftover < 1) return width;
        foreach (var group in groups)
            if (group.Stretch(leftover)) return MeasureChildren();
        return width;
    }

    private double Squeezable() => Children.Where(child => child is not RibbonGroupView).Sum(child => child.DesiredSize.Width * SeparatorYield);

    private double MeasureChildren()
    {
        var total = 0.0;

        foreach (var child in Children)
        {
            child.Measure(Size.Infinity);
            total += child.DesiredSize.Width;
        }

        return total;
    }

    private double DesiredHeight()
    {
        var height = 0.0;

        foreach (var child in Children)
            height = Math.Max(height, child.DesiredSize.Height);

        return height;
    }
}
