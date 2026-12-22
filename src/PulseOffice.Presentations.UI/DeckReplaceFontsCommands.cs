using PulseOffice.Localization;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Presentations.UI;

public sealed class DeckReplaceFontsCommands(
    IActiveDeckContext context,
    IDeckFontReplacement replacement,
    IDialogService dialogs,
    PulseOffice.UI.Controls.Fonts.IFontPickerFactory fonts,
    ITextCatalog texts) : DeckCommandSet(context)
{
    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        Prototype("deck.format.replaceFonts") with
        {
            Surface = CommandSurface.Advanced,
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.Target is { } t && replacement.Used(t.Deck).Count > 0,
            Execute = (_, ct) => ReplaceAsync(ct),
        },
    ];

    private async Task ReplaceAsync(CancellationToken ct)
    {
        if (Context.Target is not { } t) return;
        var used = replacement.Used(t.Deck);
        if (used.Count == 0) return;
        var values = await dialogs.ShowAsync<Dictionary<string, object>>(
            new FormPromptView(texts["deck.replaceFonts.explanation"],
                [
                    new ChoiceField("from", texts["deck.replaceFonts.replace"], used),
                    new FontField("to", texts["deck.replaceFonts.with"], used[0], fonts),
                ], texts),
            new DialogOptions { TitleKey = "command.deck.format.replaceFonts.title", PreferredWidth = 440 }, ct).ConfigureAwait(true);
        if (values is null || Context.Target != t) return;
        var from = used[Math.Clamp(Convert.ToInt32(values["from"], System.Globalization.CultureInfo.InvariantCulture), 0, used.Count - 1)];
        if (values["to"] is not string to || string.IsNullOrWhiteSpace(to) || string.Equals(from, to, StringComparison.Ordinal)) return;
        Apply(t, from, to.Trim());
    }

    public void Apply(DeckTarget target, string from, string to)
    {
        ArgumentNullException.ThrowIfNull(target);
        using (target.Actions.History.BeginTransaction(texts["deck.action.replaceFonts"]))
        {
            var deck = target.Deck;
            if (replacement.Replace(deck.Theme, from, to) is var theme && !ReferenceEquals(theme, deck.Theme))
                target.Actions.ReplaceTheme(theme);
            foreach (var master in deck.Masters.ToList())
                if (replacement.Replace(master, from, to) is var swapped && !ReferenceEquals(swapped, master))
                    target.Actions.ReplaceMaster(swapped);
            foreach (var slide in deck.Slides)
            {
                var changed = slide.Elements.Select(element => replacement.Replace(element, from, to))
                    .Where(element => !ReferenceEquals(element, slide.Find(element.Id))).ToList();
                if (changed.Count > 0) target.Actions.ReplaceElements(slide, changed, "deck.action.replaceFonts");
            }
        }
    }
}
