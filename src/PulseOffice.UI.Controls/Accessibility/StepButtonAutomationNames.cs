using PulseOffice.UI.Controls.Services;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Fields;

namespace PulseOffice.UI.Controls.Accessibility;

public interface IStepButtonAutomationNames
{
    IDisposable Attach();

    void Name(Button button);

    void Name(NumericUpDown field);
}

public sealed class StepButtonAutomationNames(ITextCatalog texts, PulseOffice.UI.Controls.LiveLanguage.ILiveTexts? live = null) : IStepButtonAutomationNames
{
    private readonly PulseOffice.UI.Controls.LiveLanguage.ILiveTexts _live = live ?? new PulseOffice.UI.Controls.LiveLanguage.LiveTexts(texts);
    private readonly System.Runtime.CompilerServices.ConditionalWeakTable<Button, string> _given = [];

    private const string IncreasePart = "PART_IncreaseButton";
    private const string DecreasePart = "PART_DecreaseButton";

    private ClassHandlerSubscription? _subscription;

    public IDisposable Attach()
    {
        if (_subscription is { IsActive: true }) return _subscription;
        return _subscription = new ClassHandlerSubscription(() => _subscription = null,
            Control.LoadedEvent.AddClassHandler<Button>((button, _) => Name(button), RoutingStrategies.Direct),
            Control.LoadedEvent.AddClassHandler<NumericUpDown>((field, _) => Name(field), RoutingStrategies.Direct),
            AutomationProperties.NameProperty.Changed.AddClassHandler<NumericUpDown>((field, _) => Name(field)),
            AutomationProperties.HelpTextProperty.Changed.AddClassHandler<NumericUpDown>((field, _) => Name(field)),
            AutomationProperties.LabeledByProperty.Changed.AddClassHandler<NumericUpDown>((field, _) => Name(field)));
    }

    public void Name(Button button)
    {
        ArgumentNullException.ThrowIfNull(button);
        if (_given.TryGetValue(button, out _) || !string.IsNullOrEmpty(AutomationProperties.GetName(button))) return;
        var key = button.Classes.Contains(StepButtons.IncreaseRole) || IsPart(button, IncreasePart) ? "measure.increase"
            : button.Classes.Contains(StepButtons.DecreaseRole) || IsPart(button, DecreasePart) ? "measure.decrease" : null;
        if (key is null) return;
        _given.Add(button, key);
        _live.Name(button, catalog => catalog[key]);
    }

    public void Name(NumericUpDown field)
    {
        ArgumentNullException.ThrowIfNull(field);
        if (field.GetVisualDescendants().OfType<TextBox>().FirstOrDefault() is not { } entry) return;
        AutomationProperties.SetName(entry, AutomationProperties.GetName(field));
        AutomationProperties.SetHelpText(entry, AutomationProperties.GetHelpText(field));
        if (AutomationProperties.GetLabeledBy(field) is { } label) AutomationProperties.SetLabeledBy(entry, label);
        else entry.ClearValue(AutomationProperties.LabeledByProperty);
    }

    private static bool IsPart(Button button, string part) => button.Name == part && button.TemplatedParent is Spinner;
}
