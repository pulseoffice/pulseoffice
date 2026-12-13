using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;

namespace PulseOffice.Documents.UI.Canvas;

public sealed class BookSpreadFollower(ScrollViewer scroll)
{
    private (DeskLayout Layout, double Scale, double Viewport) _followed;
    private DeskArrangement? _arrangement;

    public void Follow(DeskArrangement arrangement, DeskLayout layout, double viewport)
    {
        ArgumentNullException.ThrowIfNull(arrangement);
        _arrangement = arrangement;
        var spread = (layout, arrangement.Scale, viewport);
        if (_followed == spread) return;
        _followed = spread;
        if (layout == DeskLayout.Book && arrangement.Width > viewport + 1) Dispatcher.UIThread.Post(Reveal, DispatcherPriority.Loaded);
    }

    private void Reveal()
    {
        if (_arrangement is null) return;
        if (Offset(_arrangement, new Rect(new Point(scroll.Offset.X, scroll.Offset.Y), scroll.Viewport)) is { } x) scroll.Offset = new Vector(x, scroll.Offset.Y);
    }

    public double? Offset(DeskArrangement arrangement, Rect view)
    {
        ArgumentNullException.ThrowIfNull(arrangement);
        var middle = view.Y + view.Height / 2;
        var slots = arrangement.Pages.Where(slot => slot.Y <= middle && slot.Y + slot.Height >= view.Y).ToList();
        if (slots.Count == 0 || slots.Any(slot => slot.X >= view.X && slot.X + slot.Width <= view.Right)) return null;
        var shown = slots.MinBy(slot => Math.Abs(slot.X + slot.Width / 2 - view.Center.X))!;
        return Math.Max(0, shown.X + (shown.Width - view.Width) / 2);
    }
}
