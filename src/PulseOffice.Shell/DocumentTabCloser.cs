using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Shell;

public sealed class DocumentTabCloser(IDocumentWorkspace workspace, IStatusBarService status)
{
    private readonly HashSet<OpenDocument> _closing = [];

    public async Task CloseAsync(IUnsavedChangesGuard guard, IReadOnlyList<OpenDocument> documents)
    {
        var claimed = documents.Where(_closing.Add).ToList();
        if (claimed.Count == 0) return;

        try
        {
            if (!await guard.ConfirmCloseAsync(claimed).ConfigureAwait(true)) return;
            foreach (var document in claimed) workspace.Close(document);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            status.Report(ex.Message, NotificationSeverity.Error);
        }
        finally
        {
            _closing.ExceptWith(claimed);
        }
    }
}
