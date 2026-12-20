using PulseOffice.Foundation.Diagnostics;
using PulseOffice.Localization;
using PulseOffice.Platform;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.UI.Controls.Opening;

public interface IReportedOpening
{
    Task<bool> OpenUrlAsync(string url, CancellationToken ct = default);

    Task<bool> OpenFileAsync(string path, CancellationToken ct = default);

    void OpenUrl(string url);

    void OpenFile(string path);
}

public sealed class ReportedOpening(IShellOpener opener, IStatusBarService status, ITextCatalog texts, IDiagnosticTexts diagnostics) : IReportedOpening
{
    public async Task<bool> OpenUrlAsync(string url, CancellationToken ct = default) =>
        Reported(url, await opener.OpenUrlAsync(url, ct).ConfigureAwait(true));

    public async Task<bool> OpenFileAsync(string path, CancellationToken ct = default) =>
        Reported(Path.GetFileName(path), await opener.OpenFileAsync(path, ct).ConfigureAwait(true));

    public void OpenUrl(string url) => _ = OpenUrlAsync(url);

    public void OpenFile(string path) => _ = OpenFileAsync(path);

    private bool Reported(string target, OperationResult<bool> opened)
    {
        if (opened.Succeeded) return true;
        var reason = opened.Diagnostics.FirstOrDefault() is { } diagnostic ? diagnostics.Describe(diagnostic) : string.Empty;
        status.Report(texts.Format("opener.failed", target, reason), NotificationSeverity.Error);
        return false;
    }
}
