using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace PulseOffice.UI.Controls.Popovers;

public interface IMenuRoom
{
    double Below(Control anchor);

    double Within(Control anchor);
}

public sealed class MenuRoom : IMenuRoom
{
    private const double Edge = 8;

    public MenuRoom()
    {
        MenuItem.SubmenuOpenedEvent.AddClassHandler<MenuItem>((item, e) =>
        {
            if (ReferenceEquals(e.Source, item)) Limit(item);
        }, RoutingStrategies.Bubble, handledEventsToo: true);
        MenuBase.OpenedEvent.AddClassHandler<ContextMenu>((menu, _) => LimitContext(menu), RoutingStrategies.Bubble, handledEventsToo: true);
    }

    public double Below(Control anchor)
    {
        ArgumentNullException.ThrowIfNull(anchor);
        if (TopLevel.GetTopLevel(anchor) is not { } top || anchor.TranslatePoint(new Point(0, anchor.Bounds.Height), top) is not { } bottom)
            return double.PositiveInfinity;
        return Math.Max(top.Bounds.Height - bottom.Y - Edge, Within(anchor) / 2);
    }

    public double Within(Control anchor)
    {
        ArgumentNullException.ThrowIfNull(anchor);
        return Host(anchor) is { } top ? Math.Max(0, top.Bounds.Height - Edge * 2) : double.PositiveInfinity;
    }

    private static TopLevel? Host(Control anchor)
    {
        for (StyledElement? at = anchor; at is not null; at = at.Parent)
            if (at is Visual visual && TopLevel.GetTopLevel(visual) is { } top and not PopupRoot) return top;
        return TopLevel.GetTopLevel(anchor);
    }

    private void Limit(MenuItem item)
    {
        if (item.GetVisualDescendants().OfType<Popup>().FirstOrDefault() is not { Child: Control surface }) return;
        surface.MaxHeight = item.Parent is Menu ? Below(item) : Within(item);
    }

    private void LimitContext(ContextMenu menu)
    {
        var target = menu.PlacementTarget ?? menu.Parent as Control;
        if (target is null) return;
        menu.MaxHeight = Math.Min(Within(target), FromTop(menu));
    }

    public double FromTop(Control opened)
    {
        ArgumentNullException.ThrowIfNull(opened);
        if (TopLevel.GetTopLevel(opened) is not { } host || host.Screens?.ScreenFromVisual(host) is not { } screen) return double.PositiveInfinity;
        var top = host.PointToScreen(new Point(0, 0));
        return Math.Max(0, (screen.WorkingArea.Bottom - top.Y) / host.RenderScaling - Edge);
    }
}
