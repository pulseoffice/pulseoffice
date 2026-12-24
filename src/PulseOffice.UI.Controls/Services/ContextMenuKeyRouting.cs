using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace PulseOffice.UI.Controls.Services;

public interface IContextMenuKeyRouting
{
    IDisposable Attach();

    bool Route(KeyEventArgs e);
}

public sealed class ContextMenuKeyRouting(IContextMenuKey keys) : IContextMenuKeyRouting
{
    private ClassHandlerSubscription? _subscription;

    public IDisposable Attach()
    {
        if (_subscription is { IsActive: true }) return _subscription;
        return _subscription = new ClassHandlerSubscription(() => _subscription = null,
            InputElement.KeyDownEvent.AddClassHandler<TopLevel>((_, e) => Route(e), RoutingStrategies.Bubble));
    }

    public bool Route(KeyEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        if (e.Handled || e.Key == Key.Apps || !keys.Matches(e) || e.Source is not Control source) return false;
        var request = new ContextRequestedEventArgs();
        source.RaiseEvent(request);
        e.Handled = request.Handled;
        return request.Handled;
    }
}
