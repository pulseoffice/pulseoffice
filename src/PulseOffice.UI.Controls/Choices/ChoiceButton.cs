using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;

namespace PulseOffice.UI.Controls.Choices;

public sealed class ChoiceButton : Button
{
    private ChoiceButtonAutomationPeer? _peer;

    protected override Type StyleKeyOverride => typeof(Button);

    public bool? IsChosen
    {
        get;
        set
        {
            if (field == value) return;
            var before = field;
            field = value;
            _peer?.Tell(before, value);
        }
    }

    protected override AutomationPeer OnCreateAutomationPeer() => _peer = new ChoiceButtonAutomationPeer(this);
}

public sealed class ChoiceButtonAutomationPeer(ChoiceButton owner) : ButtonAutomationPeer(owner), IToggleProvider
{
    public ToggleState ToggleState => StateOf(owner.IsChosen);

    public void Toggle() => Invoke();

    internal void Tell(bool? before, bool? now) =>
        RaisePropertyChangedEvent(TogglePatternIdentifiers.ToggleStateProperty, StateOf(before), StateOf(now));

    protected override object? GetProviderCore(Type providerType) =>
        providerType == typeof(IToggleProvider) && owner.IsChosen is null ? null : base.GetProviderCore(providerType);

    private static ToggleState StateOf(bool? chosen) => chosen == true ? ToggleState.On : ToggleState.Off;
}

public static class ChosenMark
{
    private const string ChosenClass = "checked";

    public static void MarkChosen(this Control control, bool? chosen)
    {
        ArgumentNullException.ThrowIfNull(control);
        control.Classes.Set(ChosenClass, chosen == true);
        if (control is ChoiceButton button) button.IsChosen = chosen;
    }
}
