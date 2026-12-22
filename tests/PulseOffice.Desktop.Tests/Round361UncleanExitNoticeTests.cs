using PulseOffice.Desktop.Composition;
using PulseOffice.Foundation.Diagnostics;
using PulseOffice.Localization;
using PulseOffice.Platform;
using PulseOffice.Shell;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Services;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class Round361UncleanExitNoticeTests
{
    private sealed class CrashedMarker : IRunMarker
    {
        public bool PreviousRunCrashed => true;

        public void Begin()
        {
        }

        public void End()
        {
        }
    }

    private sealed class NoOpener : IShellOpener
    {
        public OperationResult<bool> OpenUrl(string url) => OperationResult<bool>.Ok(true);

        public OperationResult<bool> OpenFile(string path) => OperationResult<bool>.Ok(true);
    }

    [Fact]
    public void The_crash_notice_stays_in_the_messages_list_with_its_log_action()
    {
        var history = new NotificationHistory(TimeProvider.System);
        var status = new StatusBarService(TimeProvider.System, new NotificationCenter(TimeProvider.System), history);
        var texts = new TextCatalog(UiLanguage.English);

        new UncleanExitNotice(new CrashedMarker(), status, new NoOpener(), texts).Show();

        var entry = Assert.Single(history.Entries);
        Assert.Equal(texts["crash.notice"], entry.Notification.Message);
        Assert.NotNull(entry.Notification.Action);
    }
}
