using PulseOffice.Charts;
using PulseOffice.Localization;
using PulseOffice.Presentations;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Charts;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Presentations.UI.ObjectDialogs;

public sealed class ChartDataEditDialog(
    IChartDataEditor editor,
    IInlineChartData inline,
    PulseOffice.Text.Rich.ITextCultures cultures,
    IActiveDeckContext context,
    IDialogService dialogs,
    ITextCatalog texts) : DeckObjectDialog(context, dialogs, texts)
{
    public override string Id => "deck.chart.editData";

    protected override CommandSurface Surface => CommandSurface.Advanced | CommandSurface.ContextMenu;

    protected override string HistoryKey => "command.deck.chart.editData.title";

    protected override bool Accepts(SlideElement element) => element is ObjectElement { Content: ChartDefinition };

    protected override async Task<SlideElement?> EditAsync(SlideElement element, Presentation deck, CancellationToken ct)
    {
        var target = (ObjectElement)element;
        var chart = (ChartDefinition)target.Content;
        return await editor.EditAsync(chart, inline.For(chart), cultures.For(deck.TextLanguage), ct).ConfigureAwait(true) is { } data
            ? target with { Content = inline.Settle(editor.Apply(chart, data)) }
            : null;
    }
}
