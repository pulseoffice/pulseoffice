using PulseOffice.Foundation.Modules;
using PulseOffice.Settings;

namespace PulseOffice.Presentations.UI;

public interface IDeckPaneSizes
{
    double SlidePane { get; set; }

    double SorterSlide { get; set; }

    bool InspectorOpen { get; set; }
}

public sealed class DeckPaneSettings : ISettingsProvider
{
    public const string SlidePane = "deck.view.slidePaneWidth";

    public const string SorterSlide = "deck.view.sorterSlideWidth";

    public const string InspectorOpen = "deck.view.inspectorOpen";

    public const int NarrowestPane = 140;

    public const int WidestPane = 480;

    public const int SmallestSlide = 120;

    public const int LargestSlide = 560;

    public IEnumerable<SettingDefinition> GetSettings() =>
    [
        Width(SlidePane, 210, NarrowestPane, WidestPane),
        Width(SorterSlide, 280, SmallestSlide, LargestSlide),
        new SettingDefinition
        {
            Key = InspectorOpen,
            Kind = SettingKind.Boolean,
            DefaultValue = false,
            Category = "documents/presentations",
            Module = ModuleKind.Presentations,
            Keywords = ["transition", "animation", "inspector", "pane", "presentation"],
        },
    ];

    private SettingDefinition Width(string key, int standard, int smallest, int largest) => new()
    {
        Key = key,
        Kind = SettingKind.Integer,
        DefaultValue = standard,
        Minimum = smallest,
        Maximum = largest,
        Category = "documents/presentations",
        Module = ModuleKind.Presentations,
        Keywords = ["slide", "thumbnail", "sorter", "width", "presentation"],
    };
}

public sealed class RememberedDeckPaneSizes(ISettingsService settings) : IDeckPaneSizes
{
    public double SlidePane
    {
        get => settings.Get<int>(DeckPaneSettings.SlidePane);
        set => Remember(DeckPaneSettings.SlidePane, value, DeckPaneSettings.NarrowestPane, DeckPaneSettings.WidestPane);
    }

    public double SorterSlide
    {
        get => settings.Get<int>(DeckPaneSettings.SorterSlide);
        set => Remember(DeckPaneSettings.SorterSlide, value, DeckPaneSettings.SmallestSlide, DeckPaneSettings.LargestSlide);
    }

    public bool InspectorOpen
    {
        get => settings.Get<bool>(DeckPaneSettings.InspectorOpen);
        set
        {
            if (!settings.IsLocked(DeckPaneSettings.InspectorOpen) && settings.Get<bool>(DeckPaneSettings.InspectorOpen) != value)
                settings.Set(DeckPaneSettings.InspectorOpen, value);
        }
    }

    private void Remember(string key, double value, int smallest, int largest)
    {
        var width = Math.Clamp((int)Math.Round(value), smallest, largest);
        if (!settings.IsLocked(key) && settings.Get<int>(key) != width) settings.Set(key, width);
    }
}

public sealed class SessionDeckPaneSizes : IDeckPaneSizes
{
    public double SlidePane { get; set; } = 210;

    public double SorterSlide { get; set; } = 280;

    public bool InspectorOpen { get; set; }
}
