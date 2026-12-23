using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace PulseOffice.UI.Controls.Services;

public interface IContextMenuKeyRouting
{
    void Attach();

    bool Route(KeyEventArgs e);
}

public sealed class ContextMenuKeyRouting(IContextMenuKey keys) : IContextMenuKeyRouting
{
    private bool _attached;

    public void Attach()
    {
        if (_attached) return;
        _attached = true;
        InputElement.KeyDownEvent.AddClassHandler<TopLevel>((_, e) => Route(e), RoutingStrategies.Bubble);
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
