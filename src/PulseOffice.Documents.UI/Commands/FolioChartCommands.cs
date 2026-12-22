using PulseOffice.Charts;
using PulseOffice.Documents.Objects;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.UI.Commands;

namespace PulseOffice.Documents.UI.Commands;

public sealed class FolioChartCommands(
    IActiveFolioContext context,
    IFolioObjectEditing objects,
    PulseOffice.UI.Controls.Formatting.IFormatPanelOpener format,
    PulseOffice.UI.Controls.Formatting.IChartPartFocus parts) : FolioCommandSet(context)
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
    ];

    private ChartDefinition? Chart(FolioEditor editor) =>
        objects.Selected(editor) is { Content: EmbeddedContent { Value: ChartDefinition chart } } ? chart : null;

    private void Edit()
    {
        if (Editor is not { } editor || Chart(editor) is null) return;
        format.Open(parts.Take() ?? PulseOffice.UI.Controls.Formatting.ChartPartFocus.TypeSection);
    }
}
