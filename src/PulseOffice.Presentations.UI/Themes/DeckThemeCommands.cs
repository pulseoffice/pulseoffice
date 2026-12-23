using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using PulseOffice.Presentations;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Presentations.UI.Themes;

public sealed class DeckThemeCommands(
    IActiveDeckContext context,
    IThemeChoices choices,
    IThemeNames names,
    IThemePreviews previews,
    IMasterFactory masters,
    Design.IDeckPanelEditing panels,
    PulseOffice.UI.Controls.Fonts.IFontPickerFactory fonts,
    ITextCatalog texts,
    PulseOffice.UI.Controls.Galleries.IGalleryNavigator navigator,
    ThemeMasterLookup lookup) : DeckCommandSet(context)
{
    private readonly Dictionary<(Theme, SlideMaster), SlideMaster> _masters = [];
    private PulseOffice.UI.Controls.Panels.LivePreviewSession? _hover;

    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        Prototype("deck.design.themeDialog") with
        {
            Surface = CommandSurface.Advanced,
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.Target is { } t && t.CurrentSlide() is not null,
            Execute = (_, ct) => DialogAsync(ct),
        },

        Prototype("deck.design.themes") with
        {
            Surface = CommandSurface.Ribbon | CommandSurface.Palette,
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.Target is { } t && t.CurrentSlide() is not null,
            RibbonControl = new ChoiceSpec(Gallery, Current)
            {
                Look = RibbonChoiceLook.Band,
                Band = new RibbonBandSpec(1, 6, 16.0 / 9.0) { PopoverTileWidth = 176, PopoverColumns = 4, Proportion = Proportion },
                MoreCommandId = "deck.design.themeDialog",
                Hover = Preview,
            },
            Execute = (ctx, ct) => ctx.Argument is string key ? Apply(key) : DialogAsync(ct),
        },
    ];

    private IReadOnlyList<RibbonChoice> Gallery()
    {
        if (Context.Target is not { } t) return [];
        return [.. choices.For(t.Deck).Select((choice, index) => new RibbonChoice(Key(choice, index), names.Display(choice))
        {
            Thumbnail = new ThemeThumbnail(choice.Theme, MasterOf(t.Deck, choice), t.Deck.Size),
            Section = texts[choice.Origin == ThemeOrigin.Document ? "deck.theme.inDocument" : "deck.theme.catalog"],
        })];
    }

    private SlideMaster MasterOf(Presentation deck, ThemeChoice choice)
    {
        if (choice.Origin == ThemeOrigin.Document) return choices.Design(deck, choice).Master;
        if (!_masters.TryGetValue((choice.Theme, deck.Master), out var master))
            _masters[(choice.Theme, deck.Master)] = master = choices.Design(deck, choice).Master;
        return master;
    }

    private double Proportion() =>
        Context.Target is { Deck.Size: var size } && size.Height.Value > 0 ? (double)size.Width.Value / size.Height.Value : 16.0 / 9.0;

    private string? Current()
    {
        if (Context.Target is not { } t) return null;
        var options = choices.For(t.Deck);
        var index = t.CurrentSlide() is { } slide ? choices.IndexOf(t.Deck.ThemeOf(slide), options) : choices.IndexOfCurrent(t.Deck, options);
        return index >= 0 ? Key(options[index], index) : null;
    }

    private string Key(ThemeChoice choice, int index) =>
        choice.Origin == ThemeOrigin.Document ? $"document:{index}" : choice.Theme.Name;

    public void Preview(string? key)
    {
        if (_hover is not null && !_hover.Showing) _hover = null;
        _hover?.Revert();
        _hover = null;
        if (key is null || Context.Target is not { } t || Chosen(t, key) is not { } chosen) return;
        _hover = new PulseOffice.UI.Controls.Panels.LivePreviewSession(t.Actions.History, texts["deck.action.theme"]);
        _hover.Show(() =>
        {
            var design = Design(t, chosen, chosen.Theme);
            t.Actions.ApplyTheme(design.Theme, design.Master);
        });
    }

    private ThemeChoice? Chosen(DeckTarget t, string key)
    {
        var chosen = choices.For(t.Deck).Select((choice, index) => (choice, index)).FirstOrDefault(entry => Key(entry.choice, entry.index) == key).choice;
        return chosen is null || chosen.Theme == t.Deck.Theme ? null : chosen;
    }

    private Task Apply(string key)
    {
        Preview(null);
        if (Context.Target is not { } t || Chosen(t, key) is not { } chosen) return Task.CompletedTask;

        choices.Remember(t.Deck);
        var design = Design(t, chosen, chosen.Theme);
        t.Actions.ApplyTheme(design.Theme, design.Master);
        return Task.CompletedTask;
    }

    private DocumentDesign Design(DeckTarget t, ThemeChoice choice, Theme theme)
    {
        var design = choices.Design(t.Deck, choice);
        if (choice.Origin != ThemeOrigin.Catalog) return new DocumentDesign(theme, design.Master with { Theme = theme });
        var current = t.Deck.Master;
        var automatic = string.Equals(current.Name, current.Theme.Name, StringComparison.Ordinal)
            || string.Equals(current.Name, names.Display(current.Theme), StringComparison.Ordinal);
        return new DocumentDesign(theme, design.Master with { Theme = theme, Name = automatic ? names.Display(theme) : current.Name });
    }

    private async Task DialogAsync(CancellationToken ct)
    {
        if (Context.Target is not { } t) return;
        var current = t.Deck.Theme;
        var opened = t.CurrentSlide();
        var result = await panels.EditAsync<ThemeDialogChoice>(t, "deck.theme", texts["deck.action.theme"],
            new ThemeDialogView(t.Deck, new ThemeDialogServices(choices, names, previews, fonts, texts, navigator), inPanel: true),
            preview => Apply(t, opened, current, preview, remember: false), ct).ConfigureAwait(true);
        if (result is null) return;
        Apply(t, opened, current, result, remember: true);
    }

    private void Apply(DeckTarget t, Slide? opened, Theme current, ThemeDialogChoice result, bool remember)
    {
        var theme = result.Choice.Theme with { Fonts = result.Fonts };

        if (result.Scope == ThemeScope.CurrentSlide)
        {
            if (opened is null || !Holds(t, opened)) return;
            ApplyToSlide(t, opened, theme);
            return;
        }

        if (remember) choices.Remember(t.Deck);
        if (result.Choice.Theme == current && result.Fonts == current.Fonts) return;
        var design = Design(t, result.Choice, theme);
        t.Actions.ApplyTheme(design.Theme, design.Master);
    }

    private void ApplyToSlide(DeckTarget t, Slide slide, Theme theme)
    {
        var existing = lookup.Find(t.Deck, theme);
        using var transaction = t.Actions.History.BeginTransaction(texts["deck.action.theme"]);
        var master = existing ?? masters.CreateStandard(theme, t.Deck.Size) with
        {
            Id = t.Deck.NextMasterId(),
            Name = names.Display(theme),
        };
        if (existing is null) t.Actions.AddMaster(master);
        t.Actions.Layouts.ChangeMaster([slide], master);
    }
}
