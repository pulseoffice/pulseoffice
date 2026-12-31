using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using PulseOffice.Platform;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.UI.Controls.Accessibility;

public interface IAutomationNameChanges
{
    IDisposable Attach();
}

public sealed class AutomationNameChanges(IHostSystem host) : IAutomationNameChanges
{
    public static readonly AttachedProperty<bool> HeldProperty =
        AvaloniaProperty.RegisterAttached<AutomationNameChanges, Control, bool>("Held");

    public static readonly AttachedProperty<bool> ValuesAreHeldProperty =
        AvaloniaProperty.RegisterAttached<AutomationNameChanges, Control, bool>("ValuesAreHeld", inherits: true);

    private ClassHandlerSubscription? _subscription;

    public IDisposable Attach()
    {
        if (_subscription is { IsActive: true }) return _subscription;
        return _subscription = new ClassHandlerSubscription(() => _subscription = null,
            Window.WindowOpenedEvent.AddClassHandler<Window>((window, _) => window.SetValue(ValuesAreHeldProperty, host.Kind == HostSystemKind.Linux)),
            AutomationProperties.NameProperty.Changed.AddClassHandler<Control>((control, change) => Tell(control, AutomationElementIdentifiers.NameProperty, change)),
            AutomationProperties.HelpTextProperty.Changed.AddClassHandler<Control>((control, change) => Tell(control, AutomationElementIdentifiers.HelpTextProperty, change)));
    }

    private static void Tell(Control control, AutomationProperty property, AvaloniaPropertyChangedEventArgs change)
    {
        if (!control.GetValue(HeldProperty)) ControlAutomationPeer.FromElement(control)?.RaisePropertyChangedEvent(property, change.OldValue, change.NewValue);
    }
}
