using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;

namespace PulseOffice.UI.Controls.Fonts;

public sealed class FontPickerAutomationPeer : ControlAutomationPeer, IValueProvider, IExpandCollapseProvider
{
    private readonly FontPicker _picker;
    private string _value;
    private bool _open;

    public FontPickerAutomationPeer(FontPicker picker) : base(picker)
    {
        _picker = picker;
        _value = picker.Shown;
        picker.ShownChanged += (_, _) => RefreshValue();
        picker.OpenChanged += (_, _) => RefreshOpen();
    }

    public bool IsReadOnly => !_picker.IsEffectivelyEnabled;

    public string? Value => _picker.Shown;

    public ExpandCollapseState ExpandCollapseState => _picker.IsOpen ? ExpandCollapseState.Expanded : ExpandCollapseState.Collapsed;

    public bool ShowsMenu => true;

    public void SetValue(string? value)
    {
        if (!string.IsNullOrWhiteSpace(value)) _picker.Show(value);
    }

    public void Expand() => _picker.Open();

    public void Collapse() => _picker.Close();

    protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.ComboBox;

    protected override string? GetNameCore()
    {
        var own = base.GetNameCore();
        return string.IsNullOrWhiteSpace(own) ? _picker.Title : own;
    }

    private void RefreshValue()
    {
        var now = _picker.Shown;
        if (string.Equals(now, _value, StringComparison.Ordinal)) return;
        var before = _value;
        _value = now;
        RaisePropertyChangedEvent(ValuePatternIdentifiers.ValueProperty, before, now);
    }

    private void RefreshOpen()
    {
        var before = _open ? ExpandCollapseState.Expanded : ExpandCollapseState.Collapsed;
        _open = _picker.IsOpen;
        RaisePropertyChangedEvent(ExpandCollapsePatternIdentifiers.ExpandCollapseStateProperty, before, ExpandCollapseState);
    }
}
