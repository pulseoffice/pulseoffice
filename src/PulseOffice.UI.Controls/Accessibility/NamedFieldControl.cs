using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;

namespace PulseOffice.UI.Controls.Accessibility;

public abstract class NamedFieldControl : UserControl
{
    static NamedFieldControl() => Avalonia.Automation.AutomationProperties.ControlTypeOverrideProperty.OverrideDefaultValue<NamedFieldControl>(null);

    private bool _namesField;

    protected abstract Control Field { get; }

    protected override AutomationPeer OnCreateAutomationPeer() => new FieldAutomationPeer(this, namedByField: true);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == AutomationProperties.NameProperty)
        {
            _namesField = _namesField || string.IsNullOrEmpty(AutomationProperties.GetName(Field));
            if (_namesField) AutomationProperties.SetName(Field, change.GetNewValue<string?>());
        }
        else if (change.Property == AutomationProperties.LabeledByProperty)
        {
            if (change.GetNewValue<Control?>() is { } label) AutomationProperties.SetLabeledBy(Field, label);
            else Field.ClearValue(AutomationProperties.LabeledByProperty);
        }
        else if (change.Property == AutomationProperties.HelpTextProperty)
            AutomationProperties.SetHelpText(Field, change.GetNewValue<string?>());
    }
}
