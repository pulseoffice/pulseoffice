using PulseOffice.Localization;
using PulseOffice.Scripting;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Scripting.Editor;

public interface IBoundMacroNotices
{
    void Missing(string name);

    void Report(string name, ScriptResult? result);
}

public sealed class BoundMacroNotices(IStatusBarService status, ITextCatalog texts) : IBoundMacroNotices
{
    public void Missing(string name) =>
        status.Report(texts.Format("macro.bound.missing", name), NotificationSeverity.Warning);

    public void Report(string name, ScriptResult? result)
    {
        if (result is not { Succeeded: false }) return;
        var reason = result.Diagnostics.Count > 0 ? result.Diagnostics[0].Describe(key => texts[key]) : string.Empty;
        status.Report(texts.Format("macro.bound.failed", name, reason), NotificationSeverity.Warning);
    }
}
