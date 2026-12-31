using PulseOffice.Shell;

namespace PulseOffice.Sheets.UI.Scripting;

public sealed class LedgerRecordedPlace(IActiveSheetContext context) : IRecordedPlace
{
    public IReadOnlyList<ScriptCallStep> Of(object model)
    {
        if (model is not Workbook workbook || !ReferenceEquals(context.Workbook, workbook)) return [];

        var select = new ScriptCallStep("sheet", "Select", [string.Join(';', context.Areas)]);
        return workbook.Sheets.Count > 1
            ? [new ScriptCallStep("doc", "Activate", [workbook.Sheets[context.SheetIndex].Name]), select]
            : [select];
    }
}
