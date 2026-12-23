using PulseOffice.UI.Controls.Notifications;

namespace PulseOffice.Sheets.UI;

public static class LedgerRemedies
{
    public static CommandNotificationAction UnprotectSheet { get; } =
        new("ledger.worksheet.protect", "notification.action.unprotectSheet");

    public static CommandNotificationAction UnlockRange { get; } =
        new("ledger.worksheet.unlockRange", "notification.action.unlockRange");

    public static CommandNotificationAction WorkbookLinks { get; } =
        new("ledger.data.workbookLinks", "notification.action.workbookLinks");

    public static CommandNotificationAction UnprotectStructure { get; } =
        new("ledger.file.protectStructure", "notification.action.unprotectStructure");
}
