using PulseOffice.Localization;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Sheets.UI;

public interface ILedgerCommentProtection
{
    bool Blocks(Worksheet sheet);

    bool Refuses(Worksheet sheet);
}

public sealed class LedgerCommentProtection(IStatusBarService status, ITextCatalog texts) : ILedgerCommentProtection
{
    public bool Blocks(Worksheet sheet)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        return sheet.Protection.BlocksObjects;
    }

    public bool Refuses(Worksheet sheet)
    {
        if (!Blocks(sheet)) return false;

        status.Report(texts["status.protection.objects"], NotificationSeverity.Error, LedgerRemedies.UnprotectSheet);
        return true;
    }
}
