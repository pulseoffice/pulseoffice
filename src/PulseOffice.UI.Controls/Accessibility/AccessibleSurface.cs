using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;

namespace PulseOffice.UI.Controls.Accessibility;

public interface IAccessibleSurface
{
    AutomationControlType AccessibleRole { get; }

    string AccessibleValue { get; }

    bool AccessibleValueIsFixed => true;

    bool NameTellsValue => false;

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

    public bool IsReadOnly => _surface.AccessibleValueIsFixed;

    public string? Value => _surface.AccessibleValue;

    public void SetValue(string? value) => throw new InvalidOperationException("The document surface is read through its editing commands.");

    protected override string? GetNameCore()
    {
        var name = base.GetNameCore();
        return _surface.NameTellsValue ? Told(name, _surface.AccessibleValue) : name;
    }

    protected override AutomationControlType GetAutomationControlTypeCore() => _surface.AccessibleRole;

    protected override IReadOnlyList<AutomationPeer>? GetChildrenCore() => null;

    protected override bool IsContentElementCore() => true;

    protected override bool IsControlElementCore() => true;

    private static string Told(string? name, string value) =>
        string.Join(", ", new[] { name, value }.Where(part => !string.IsNullOrEmpty(part)));

    private void Refresh()
    {
        var now = _surface.AccessibleValue;
        if (string.Equals(now, _value, StringComparison.Ordinal)) return;
        var before = _value;
        _value = now;
        if (!Owner.GetValue(AutomationNameChanges.ValuesAreHeldProperty)) RaisePropertyChangedEvent(ValuePatternIdentifiers.ValueProperty, before, now);
        if (!_surface.NameTellsValue) return;
        var name = base.GetNameCore();
        RaisePropertyChangedEvent(AutomationElementIdentifiers.NameProperty, Told(name, before), Told(name, now));
    }
}
