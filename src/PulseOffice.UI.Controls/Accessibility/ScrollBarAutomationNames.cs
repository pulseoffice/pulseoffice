using PulseOffice.UI.Controls.Services;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using PulseOffice.Localization;

namespace PulseOffice.UI.Controls.Accessibility;

public interface IScrollBarAutomationNames
{
    IDisposable Attach();

    void Name(ScrollBar bar);

    void Name(Slider slider);
}

public sealed class ScrollBarAutomationNames(ITextCatalog texts, PulseOffice.UI.Controls.LiveLanguage.ILiveTexts? live = null) : IScrollBarAutomationNames
{
    private readonly PulseOffice.UI.Controls.LiveLanguage.ILiveTexts _live = live ?? new PulseOffice.UI.Controls.LiveLanguage.LiveTexts(texts);
    private readonly System.Runtime.CompilerServices.ConditionalWeakTable<Control, string> _given = [];
    private readonly System.Runtime.CompilerServices.ConditionalWeakTable<Control, string> _originals = [];
    private readonly System.Runtime.CompilerServices.ConditionalWeakTable<Control, object> _followed = [];

    private readonly IReadOnlyDictionary<string, string> Keys = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["Line up"] = "scrollBar.lineUp",
        ["Line down"] = "scrollBar.lineDown",
        ["Line left"] = "scrollBar.lineLeft",
        ["Line right"] = "scrollBar.lineRight",
        ["Column left"] = "scrollBar.lineLeft",
        ["Column right"] = "scrollBar.lineRight",
        ["Page up"] = "scrollBar.pageUp",
        ["Page down"] = "scrollBar.pageDown",
        ["Page left"] = "scrollBar.pageLeft",
        ["Page right"] = "scrollBar.pageRight",
    };

    private ClassHandlerSubscription? _subscription;

    public IDisposable Attach()
    {
        if (_subscription is { IsActive: true }) return _subscription;
        return _subscription = new ClassHandlerSubscription(() => _subscription = null,
            Control.LoadedEvent.AddClassHandler<ScrollBar>((bar, _) => Name(bar), RoutingStrategies.Direct),
            Control.LoadedEvent.AddClassHandler<Slider>((slider, _) => Name(slider), RoutingStrategies.Direct),
            TemplatedControl.TemplateAppliedEvent.AddClassHandler<ScrollBar>((bar, _) => Name(bar), RoutingStrategies.Direct),
            TemplatedControl.TemplateAppliedEvent.AddClassHandler<Slider>((slider, _) => Name(slider), RoutingStrategies.Direct),
            Control.LoadedEvent.AddClassHandler<Thumb>((part, _) => NameSliderOf(part), RoutingStrategies.Direct),
            Control.LoadedEvent.AddClassHandler<RepeatButton>((part, _) => NameSliderOf(part), RoutingStrategies.Direct));
    }

    public void Name(ScrollBar bar)
    {
        ArgumentNullException.ThrowIfNull(bar);
        FollowLanguage(bar, () => Rename(bar));
    }

    public void Name(Slider slider)
    {
        ArgumentNullException.ThrowIfNull(slider);
        FollowLanguage(slider, () => Rename(slider));
    }

    private void FollowLanguage(Control control, Action rename)
    {
        if (_followed.TryGetValue(control, out _))
        {
            rename();
            return;
        }
        _followed.Add(control, rename);
        _live.Follow(control, rename);
    }

    private void Rename(ScrollBar bar)
    {
        var current = AutomationProperties.GetName(bar);
        if (string.IsNullOrEmpty(current) || (_given.TryGetValue(bar, out var given) && given == current))
            Give(bar, texts[bar.Orientation == Avalonia.Layout.Orientation.Vertical ? "scrollBar.vertical" : "scrollBar.horizontal"]);
        foreach (var part in bar.GetVisualDescendants().OfType<Control>())
        {
            if (part is Thumb)
                AutomationProperties.SetName(part, texts["scrollBar.thumb"]);
            else if (part is RepeatButton && Keys.TryGetValue(Original(part), out var key))
                AutomationProperties.SetName(part, texts[key]);
        }
    }

    private void Rename(Slider slider)
    {
        var vertical = slider.Orientation == Avalonia.Layout.Orientation.Vertical;
        foreach (var part in slider.GetVisualDescendants().OfType<Control>())
        {
            if (part is Thumb)
                AutomationProperties.SetName(part, texts["scrollBar.thumb"]);
            else if (part is RepeatButton { Name: "PART_DecreaseButton" })
                AutomationProperties.SetName(part, texts[vertical ? "scrollBar.pageDown" : "scrollBar.pageLeft"]);
            else if (part is RepeatButton { Name: "PART_IncreaseButton" })
                AutomationProperties.SetName(part, texts[vertical ? "scrollBar.pageUp" : "scrollBar.pageRight"]);
        }
    }

    private void Give(ScrollBar bar, string name)
    {
        _given.AddOrUpdate(bar, name);
        AutomationProperties.SetName(bar, name);
    }

    private void NameSliderOf(Control part)
    {
        if (part.TemplatedParent is Slider slider) Name(slider);
    }

    private string Original(Control part)
    {
        if (_originals.TryGetValue(part, out var original)) return original;
        var current = AutomationProperties.GetName(part) ?? string.Empty;
        var english = Keys.Keys.FirstOrDefault(name => texts[Keys[name]] == current) ?? current;
        if (Keys.ContainsKey(english)) _originals.Add(part, english);
        return english;
    }
}
