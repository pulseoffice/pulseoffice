using Avalonia.Controls;
using Avalonia.Interactivity;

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
        Button.ClickEvent.AddClassHandler<Button>((button, _) => Note(button), RoutingStrategies.Bubble, handledEventsToo: true);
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
