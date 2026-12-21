using PulseOffice.UI.Commands;

namespace PulseOffice.Sheets.UI;

public sealed class LedgerCommands(
    LedgerCellFormatCommands cellFormat,
    LedgerPaneCommands panes,
    LedgerEditDataCommands editData,
    LedgerConditionalRuleCommands conditional,
    LedgerChartCommands charts,
    LedgerShapeCommands shapes,
    LedgerShapeListCommands shapeLists,
    LedgerShapeColourCommands shapeColours,
    LedgerGalleryCommands gallery,
    IPackagedObjectActivation? packaged = null,
    Slicers.LedgerSlicerCommands? slicers = null)
{
    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        .. cellFormat.GetCommands(),
        .. panes.GetCommands(),
        .. editData.GetCommands(),
        .. conditional.GetCommands(),
        .. charts.GetCommands(),
        .. shapes.GetCommands(),
        .. shapeLists.GetCommands(),
        .. shapeColours.GetCommands(),
    ];

    public void EditSelectedObject()
    {
        if (slicers?.EditSelected() == true) return;
        if (packaged?.Open(PulseOffice.Foundation.Modules.ModuleKind.Sheets) == true) return;
        if (!gallery.TryEditSelectedFontwork()) charts.EditSelectedChart();
    }
}
