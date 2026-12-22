using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using PulseOffice.Localization;

namespace PulseOffice.UI.Controls.Accessibility;

public interface IScrollBarAutomationNames
{
    void Attach();

    void Name(ScrollBar bar);
}

public sealed class ScrollBarAutomationNames(ITextCatalog texts) : IScrollBarAutomationNames
{
    private readonly IReadOnlyDictionary<string, string> Keys = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["Line up"] = "scrollBar.lineUp",
        ["Line down"] = "scrollBar.lineDown",
        ["Line left"] = "scrollBar.lineLeft",
        ["Line right"] = "scrollBar.lineRight",
        ["Page up"] = "scrollBar.pageUp",
        ["Page down"] = "scrollBar.pageDown",
        ["Page left"] = "scrollBar.pageLeft",
        ["Page right"] = "scrollBar.pageRight",
    };

    private bool _attached;

    public void Attach()
    {
        if (_attached) return;
        _attached = true;
        Control.LoadedEvent.AddClassHandler<ScrollBar>((bar, _) => Name(bar), RoutingStrategies.Direct);
    }

    public void Name(ScrollBar bar)
    {
        ArgumentNullException.ThrowIfNull(bar);
        foreach (var part in bar.GetVisualDescendants().OfType<Control>())
        {
            if (part is Thumb)
                AutomationProperties.SetName(part, texts["scrollBar.thumb"]);
            else if (part is RepeatButton && Keys.TryGetValue(Original(part), out var key))
                AutomationProperties.SetName(part, texts[key]);
        }
    }

    private string Original(Control part)
    {
        var current = AutomationProperties.GetName(part) ?? string.Empty;
        return Keys.Keys.FirstOrDefault(english => texts[Keys[english]] == current) ?? current;
    }
}
