using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Search;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Presentations.UI;

public sealed class DeckFindCommands(
    IActiveDeckContext context, ITextCatalog texts, PulseOffice.UI.Controls.ISidePanelHost panel, IFindPanelPages pages, ITextFindHighlights highlights) : DeckCommandSet(context)
{
    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        Prototype("deck.edit.find") with
        {
            Surface = CommandSurface.Advanced,
            DefaultGesture = "Ctrl+F",
            RequiredState = DocumentState.DocumentOpen,
            EnabledWhen = _ => Context.Target is not null,
            Execute = (_, _) =>
            {
                pages.Show(panel);
                return Task.CompletedTask;
            },
        },
        Prototype("deck.edit.findReplace") with
        {
            Surface = CommandSurface.Advanced,
            RequiredState = DocumentState.DocumentOpen,
            DefaultGesture = "Ctrl+H",
            MacGesture = "Ctrl+Alt+F",
            EnabledWhen = _ => Context.Target is not null,
            Execute = (_, _) =>
            {
                pages.Show(panel, replace: true);
                return Task.CompletedTask;
            },
        },
    ];

    public IFindPanelSource PanelSource() => new TargetFindPanelSource(
        () => Context.Target is null ? null : new DeckFindTarget(Context, texts),
        Highlight,
        () => { if (Context.Target is { } shown) highlights.Clear(shown.Deck); });

    private void Highlight(FindRequest request)
    {
        if (Context.Target is not { } target) return;
        highlights.Show(target.Deck, new TextFindQuery(request.Query, request.Has(DeckFindTarget.MatchCase), request.Has(DeckFindTarget.WholeWords), request.Has(DeckFindTarget.Regex)));
    }
}
