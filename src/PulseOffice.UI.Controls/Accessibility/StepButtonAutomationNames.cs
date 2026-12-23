using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Fields;

namespace PulseOffice.UI.Controls.Accessibility;

public interface IStepButtonAutomationNames
{
    void Attach();

    void Name(Button button);
}

public sealed class StepButtonAutomationNames(ITextCatalog texts) : IStepButtonAutomationNames
{
    private bool _attached;

    public void Attach()
    {
        if (_attached) return;
        _attached = true;
        Control.LoadedEvent.AddClassHandler<Button>((button, _) => Name(button), RoutingStrategies.Direct);
    }

    public void Name(Button button)
    {
        ArgumentNullException.ThrowIfNull(button);
        if (!string.IsNullOrEmpty(AutomationProperties.GetName(button))) return;
        if (button.Classes.Contains(StepButtons.IncreaseRole)) AutomationProperties.SetName(button, texts["measure.increase"]);
        else if (button.Classes.Contains(StepButtons.DecreaseRole)) AutomationProperties.SetName(button, texts["measure.decrease"]);
    }
}
