using PulseOffice.Charts;
using PulseOffice.Documents.Objects;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.UI.Commands;

namespace PulseOffice.Documents.UI.Commands;

public sealed class FolioChartCommands(
    IActiveFolioContext context,
    IFolioObjectEditing objects,
    PulseOffice.UI.Controls.Formatting.IFormatPanelOpener format,
    PulseOffice.UI.Controls.Formatting.IChartPartFocus parts,
    PulseOffice.UI.Controls.Charts.IChartDataEditor? data = null,
    PulseOffice.UI.Controls.Charts.IInlineChartData? inline = null) : FolioCommandSet(context)
{
    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        Editing("folio.chart.edit") with
        {
            Surface = CommandSurface.Advanced | CommandSurface.ContextMenu,
            RequiredSelection = SelectionKind.Chart,
            EnabledWhen = _ => Editor is { } editor && !editor.Gate.ContentLocked() && Chart(editor) is not null,
            Execute = (_, _) => { Edit(); return Task.CompletedTask; },
        },
        Editing("folio.chart.editData") with
        {
            Surface = CommandSurface.Advanced | CommandSurface.ContextMenu,
            RequiredSelection = SelectionKind.Chart,
            EnabledWhen = _ => data is not null && inline is not null && Editor is { } editor && !editor.Gate.ContentLocked() && Chart(editor) is not null,
            Execute = (_, ct) => EditDataAsync(ct),
        },
    ];

    private async Task EditDataAsync(CancellationToken ct)
    {
        if (data is null || inline is null || Editor is not { } editor || Chart(editor) is not { } chart) return;
        var culture = editor.Services.Cultures.For(editor.Document.Language);
        if (await data.EditAsync(chart, inline.For(chart), culture, ct).ConfigureAwait(true) is not { } edited) return;
        if (!ReferenceEquals(Editor, editor) || !ReferenceEquals(Chart(editor), chart)) return;
        objects.Replace(editor, content => ReferenceEquals(content, chart) ? inline.Settle(data.Apply(chart, edited)) : content);
    }

    private ChartDefinition? Chart(FolioEditor editor) =>
        objects.Selected(editor) is { Content: EmbeddedContent { Value: ChartDefinition chart } } ? chart : null;

    private void Edit()
    {
        if (Editor is not { } editor || Chart(editor) is null) return;
        format.Open(parts.Take() ?? PulseOffice.UI.Controls.Formatting.ChartPartFocus.TypeSection);
    }
}
