using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;

namespace PulseOffice.UI.Controls.Popovers;

public interface IPromptAnchor
{
    Control? Recent();

    void Note(Control control);
}

public sealed class PromptAnchor : IPromptAnchor
{
    private const long FreshMilliseconds = 750;

    private readonly Func<long> _clock;
    private WeakReference<Control>? _last;
    private long _at;

    public PromptAnchor() : this(() => Environment.TickCount64)
    {
        Button.ClickEvent.AddClassHandler<Button>((button, _) => Note(OpenerOf(button)), RoutingStrategies.Bubble, handledEventsToo: true);
        MenuItem.ClickEvent.AddClassHandler<MenuItem>((item, _) => Note(OpenerOf(item)), RoutingStrategies.Bubble, handledEventsToo: true);
    }

    public Control OpenerOf(Control control)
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

    public void Note(Control control)
    {
        ArgumentNullException.ThrowIfNull(control);
        _last = new WeakReference<Control>(control);
        _at = _clock();
    }

    public Control? Recent()
    {
        if (_last is null || !_last.TryGetTarget(out var control)) return null;
        if (_clock() - _at > FreshMilliseconds) return null;
        return TopLevel.GetTopLevel(control) is not null && control.IsEffectivelyVisible ? control : null;
    }
}
