using PulseOffice.Document.Commands;

namespace PulseOffice.Sheets;

public sealed class WorkbookUndoApplication(Workbook workbook) : IUndoApplication
{
    public void Apply(Action change) => workbook.InBulk(change);
}
