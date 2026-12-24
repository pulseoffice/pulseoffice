using PulseOffice.Foundation.Identity;
using PulseOffice.Sheets.Values;

namespace PulseOffice.Sheets.Engine.Recalculation;

internal sealed class RecordedEdits(Workbook workbook, IUserIdentity identity)
{
    public void Track(SheetCell cell, Cell previous, CellValue after, string? formulaAfter)
    {
        if (!workbook.Changes.IsRecording) return;

        if (previous.Value.Equals(after) && previous.Formula == formulaAfter) return;

        workbook.Changes.Record(new TrackedChange
        {
            Id = Guid.NewGuid().ToString("N"),
            SheetIndex = cell.SheetIndex,
            Address = cell.Address,
            Before = previous.Value,
            After = after,
            FormulaBefore = previous.Formula,
            FormulaAfter = formulaAfter,
            Author = identity.Name,
        });
    }
}
