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

public sealed class StepButtonAutomationNames(ITextCatalog texts) : IStepButtonAutomationNames
{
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
        if (!string.IsNullOrEmpty(AutomationProperties.GetName(button))) return;
        if (button.Classes.Contains(StepButtons.IncreaseRole)) AutomationProperties.SetName(button, texts["measure.increase"]);
        else if (button.Classes.Contains(StepButtons.DecreaseRole)) AutomationProperties.SetName(button, texts["measure.decrease"]);
    }
}
