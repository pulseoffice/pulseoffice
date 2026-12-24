using PulseOffice.UI.Controls.Services;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Fields;

namespace PulseOffice.UI.Controls.Accessibility;

public interface IStepButtonAutomationNames
{
    IDisposable Attach();

    void Name(Button button);
}

public sealed class StepButtonAutomationNames(ITextCatalog texts, PulseOffice.UI.Controls.LiveLanguage.ILiveTexts? live = null) : IStepButtonAutomationNames
{
    private readonly PulseOffice.UI.Controls.LiveLanguage.ILiveTexts _live = live ?? new PulseOffice.UI.Controls.LiveLanguage.LiveTexts(texts);
    private readonly System.Runtime.CompilerServices.ConditionalWeakTable<Button, string> _given = [];

    private ClassHandlerSubscription? _subscription;

    public IDisposable Attach()
    {
        if (_subscription is { IsActive: true }) return _subscription;
        return _subscription = new ClassHandlerSubscription(() => _subscription = null,
            Control.LoadedEvent.AddClassHandler<Button>((button, _) => Name(button), RoutingStrategies.Direct));
    }

    public void Name(Button button)
    {
        ArgumentNullException.ThrowIfNull(button);
        if (_given.TryGetValue(button, out _) || !string.IsNullOrEmpty(AutomationProperties.GetName(button))) return;
        var key = button.Classes.Contains(StepButtons.IncreaseRole) ? "measure.increase"
            : button.Classes.Contains(StepButtons.DecreaseRole) ? "measure.decrease" : null;
        if (key is null) return;
        _given.Add(button, key);
        _live.Name(button, catalog => catalog[key]);
    }
}
