using PulseOffice.Documents.Protection;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Documents.UI.Editing;

public interface IFolioEditRefusals
{
    void Report(EditVerdict verdict);
}

public sealed class FolioEditRefusals(IStatusBarService status, ITextCatalog texts) : IFolioEditRefusals
{
    public void Report(EditVerdict verdict)
    {
        if (verdict == EditVerdict.Allowed) return;
        var readOnly = verdict == EditVerdict.ReadOnlyDocument;
        var key = verdict switch
        {
            EditVerdict.ReadOnlyDocument => "folio.readOnly.blocked",
            EditVerdict.ProtectedMarks => "folio.protect.marksBlocked",
            EditVerdict.ProtectedDocument => "folio.protect.documentBlocked",
            _ => "folio.protect.blocked",
        };
        status.Report(texts[key], readOnly ? NotificationSeverity.Warning : NotificationSeverity.Error);
    }
}
