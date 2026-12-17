using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;

namespace PulseOffice.UI.Controls.Popovers;

public interface IPromptAnchor
{
    Control? Recent();

    Point? RecentSpot();

    void Note(Control control, Point? spot = null);
}

public sealed class PromptAnchor : IPromptAnchor
{
    private const long FreshMilliseconds = 750;

    private readonly Func<long> _clock;
    private WeakReference<Control>? _last;
    private Point? _spot;
    private WeakReference<TopLevel>? _pressedIn;
    private Point _pressedAt;
    private long _pressedTime;
    private long _at;

    public PromptAnchor() : this(() => Environment.TickCount64)
    {
        Button.ClickEvent.AddClassHandler<Button>((button, _) => Note(OpenerOf(button)), RoutingStrategies.Bubble, handledEventsToo: true);
        MenuItem.ClickEvent.AddClassHandler<MenuItem>((item, _) => NoteMenuItem(item), RoutingStrategies.Bubble, handledEventsToo: true);
        InputElement.PointerPressedEvent.AddClassHandler<TopLevel>((window, e) => NotePress(window, e), RoutingStrategies.Tunnel, handledEventsToo: true);
    }

    public Control OpenerOf(Control control) => Opening(control);

    private const long PressMilliseconds = 60_000;

    private void NotePress(TopLevel window, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(window).Properties.IsRightButtonPressed) return;
        NotePress(window, e.GetPosition(window));
    }

    public void NotePress(TopLevel window, Point at)
    {
        ArgumentNullException.ThrowIfNull(window);
        _pressedIn = new WeakReference<TopLevel>(window);
        _pressedAt = at;
        _pressedTime = _clock();
    }

    private void NoteMenuItem(MenuItem item)
    {
        var opener = OpenerOf(item);
        Note(opener, PressOn(opener));
    }

    private Point? PressOn(Control opener)
    {
        if (_pressedIn is null || !_pressedIn.TryGetTarget(out var window) || _clock() - _pressedTime > PressMilliseconds) return null;
        if (window.TranslatePoint(_pressedAt, opener) is not { } spot) return null;
        return new Rect(opener.Bounds.Size).Contains(spot) ? spot : null;
    }

    private static Control Opening(Control control)
    {
        ArgumentNullException.ThrowIfNull(control);
        var current = control;
        for (var depth = 0; depth < 8; depth++)
        {
            Control? menuRoot = null;
            Control? opener = null;
            foreach (var ancestor in current.GetLogicalAncestors())
            {
                if (ancestor is MenuItem item) menuRoot = item;
                else if (ancestor is Menu && menuRoot is not null) return menuRoot;
                else if (ancestor is Popup { PlacementTarget: { } target }) { opener = target; break; }
                else if (ancestor is ContextMenu { PlacementTarget: { } placed }) { opener = placed; break; }
            }
            if (opener is null) return current is MenuItem && menuRoot is not null ? menuRoot : current;
            current = opener;
        }
        return current;
    }

    public PromptAnchor(Func<long> clock) => _clock = clock ?? throw new ArgumentNullException(nameof(clock));

    public void Note(Control control, Point? spot = null)
    {
        ArgumentNullException.ThrowIfNull(control);
        _last = new WeakReference<Control>(control);
        _spot = spot;
        _at = _clock();
    }

    public Control? Recent()
    {
        if (_last is null || !_last.TryGetTarget(out var control)) return null;
        if (_clock() - _at > FreshMilliseconds) return null;
        return TopLevel.GetTopLevel(control) is not null && control.IsEffectivelyVisible ? control : null;
    }

    public Point? RecentSpot() => Recent() is not null ? _spot : null;
}
