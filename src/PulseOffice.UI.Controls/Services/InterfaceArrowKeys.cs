using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Services;

public interface IPhysicalArrowKeys
{
}

public interface IInterfaceArrowKeys
{
    IDisposable Attach();

    bool Route(KeyEventArgs e);
}

public sealed class InterfaceArrowKeys : IInterfaceArrowKeys
{
    private ClassHandlerSubscription? _subscription;

    public IDisposable Attach()
    {
        if (_subscription is { IsActive: true }) return _subscription;
        return _subscription = new ClassHandlerSubscription(() => _subscription = null,
            InputElement.KeyDownEvent.AddClassHandler<TopLevel>((_, e) => Route(e), RoutingStrategies.Tunnel));
    }

    public bool Route(KeyEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        if (e.Handled || e is MirroredKeyEventArgs || e.Key is not (Key.Left or Key.Right) || e.Source is not Control source) return false;
        if (!source.IsMirrored() || !Moves(e, source)) return false;

        e.Handled = true;
        source.RaiseEvent(new MirroredKeyEventArgs
        {
            RoutedEvent = InputElement.KeyDownEvent,
            Key = e.Key == Key.Left ? Key.Right : Key.Left,
            KeyModifiers = e.KeyModifiers,
            PhysicalKey = e.PhysicalKey,
            KeySymbol = e.KeySymbol,
            KeyDeviceType = e.KeyDeviceType,
            Source = source,
        });
        return true;
    }

    private static bool Moves(KeyEventArgs e, Control source) =>
        source is not TextBox && TopLevel.GetTopLevel(source) is not IPhysicalArrowKeys
        && (e.KeyModifiers is KeyModifiers.None or KeyModifiers.Shift || e.KeyModifiers == KeyModifiers.Control && source is TreeViewItem);

    private sealed class MirroredKeyEventArgs : KeyEventArgs
    {
    }
}
