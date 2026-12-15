using PulseOffice.Exchange;
using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Notifications;

namespace PulseOffice.UI.Controls.Services;

public sealed class StatusBarPasteNotices(IStatusBarService status, ITextCatalog texts) : IExchangePasteNotices
{
    public void NothingToPaste(ModuleKind module) => status.Report(texts["status.paste.nothing"], NotificationSeverity.Info);
}
