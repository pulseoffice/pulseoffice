using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;

namespace PulseOffice.UI.Controls.Accessibility;

public interface IAccessibleSurface
{
    AutomationControlType AccessibleRole { get; }

    string AccessibleValue { get; }

    event EventHandler? AccessibleValueChanged;
}

public sealed class AccessibleSurfacePeer : ControlAutomationPeer, IValueProvider
{
    private readonly IAccessibleSurface _surface;
    private string _value;

    public AccessibleSurfacePeer(Control owner, IAccessibleSurface surface) : base(owner)
    {
        _surface = surface ?? throw new ArgumentNullException(nameof(surface));
        _value = surface.AccessibleValue;
        surface.AccessibleValueChanged += (_, _) => Refresh();
    }

    public bool IsReadOnly => true;

    public string? Value => _surface.AccessibleValue;

    public void SetValue(string? value) => throw new InvalidOperationException("The document surface is read through its editing commands.");

    protected override AutomationControlType GetAutomationControlTypeCore() => _surface.AccessibleRole;

    protected override IReadOnlyList<AutomationPeer>? GetChildrenCore() => null;

    protected override bool IsContentElementCore() => true;

    protected override bool IsControlElementCore() => true;

    private void Refresh()
    {
        var now = _surface.AccessibleValue;
        if (string.Equals(now, _value, StringComparison.Ordinal)) return;
        var before = _value;
        _value = now;
        RaisePropertyChangedEvent(ValuePatternIdentifiers.ValueProperty, before, now);
    }
}
