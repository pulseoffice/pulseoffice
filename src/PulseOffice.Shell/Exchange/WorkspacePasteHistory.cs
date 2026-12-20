using PulseOffice.Document.Commands;
using PulseOffice.UI.Controls.Exchange;

namespace PulseOffice.Shell.Exchange;

public sealed class WorkspacePasteHistory(IDocumentWorkspace workspace) : IPasteHistorySource
{
    public UndoStack? Current => workspace.Active?.History;
}
