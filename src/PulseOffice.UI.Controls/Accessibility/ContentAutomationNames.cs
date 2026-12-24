using PulseOffice.UI.Controls.Services;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;

namespace PulseOffice.UI.Controls.Accessibility;

public interface IContentAutomationNames
{
    IDisposable Attach();

    void Name(Button control);
}

public sealed class ContentAutomationNames : IContentAutomationNames
{
    private ClassHandlerSubscription? _subscription;

    public IDisposable Attach()
    {
        if (_subscription is { IsActive: true }) return _subscription;
        return _subscription = new ClassHandlerSubscription(() => _subscription = null,
            Control.LoadedEvent.AddClassHandler<Button>((control, _) => Name(control), RoutingStrategies.Direct));
    }

    public void Name(Button control)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (control.Content is not Control content) return;
        if (!string.IsNullOrEmpty(AutomationProperties.GetName(control))) return;
        var name = TextOf(content) ?? ToolTip.GetTip(control) as string;
        if (!string.IsNullOrWhiteSpace(name)) AutomationProperties.SetName(control, name);
    }

    private static string? TextOf(Control content)
    {
        var own = AutomationProperties.GetName(content);
        if (!string.IsNullOrWhiteSpace(own)) return own;
        return content.GetSelfAndLogicalDescendants().OfType<TextBlock>()
            .Select(block => block.Text).FirstOrDefault(text => !string.IsNullOrWhiteSpace(text));
    }
}
