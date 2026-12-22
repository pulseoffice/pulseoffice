using PulseOffice.Diagnostics;
using PulseOffice.Localization;
using PulseOffice.Platform;
using PulseOffice.Shell;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Desktop.Composition;

public sealed class UncleanExitNotice(IRunMarker marker, IStatusBarService status, IShellOpener opener, ITextCatalog texts)
{
    public void Show()
    {
        if (!marker.PreviousRunCrashed) return;
        status.Report(new Notification(texts["crash.notice"], NotificationSeverity.Warning,
            new CallbackNotificationAction(texts["crash.notice.logs"], () => opener.OpenFolder(LogPaths.LogDirectory))));
    }
}
