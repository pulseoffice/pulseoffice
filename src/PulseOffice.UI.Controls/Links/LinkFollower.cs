using PulseOffice.Localization;
using PulseOffice.Platform;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.UI.Controls.Links;

public interface ILinkFollower
{
    bool Follow(string? link, Func<string, bool> place);
}

public sealed class LinkFollower(IShellOpener opener, IStatusBarService status, ITextCatalog texts, IDiagnosticTexts? diagnostics = null) : ILinkFollower
{
    public bool Follow(string? link, Func<string, bool> place)
    {
        ArgumentNullException.ThrowIfNull(place);
        if (link?.Trim() is not { Length: > 0 } target) return false;
        if (target.StartsWith('#')) return place(target);
        var opening = opener.OpenUrlAsync(target);
        if (opening.IsCompleted && !opening.Result.Succeeded)
        {
            status.Report(texts.Format("link.notOpened", target), NotificationSeverity.Warning);
            return false;
        }
        _ = ReportLateFailureAsync(opening, target);
        return true;
    }

    private async Task ReportLateFailureAsync(Task<PulseOffice.Foundation.Diagnostics.OperationResult<bool>> opening, string target)
    {
        var opened = await opening.ConfigureAwait(true);
        if (opened.Succeeded) return;
        var reason = opened.Diagnostics.FirstOrDefault() is { } diagnostic ? diagnostics?.Describe(diagnostic) ?? diagnostic.Message : string.Empty;
        status.Report(texts.Format("opener.failed", target, reason), NotificationSeverity.Error);
    }
}
