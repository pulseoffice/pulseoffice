using Microsoft.Extensions.Logging;
using PulseOffice.Documents.Styles;
using PulseOffice.Formats;
using PulseOffice.Localization;
using PulseOffice.Shell;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Documents.UI.Commands;

public interface IFolioTemplateStyles
{
    Task<StyleSheet?> ReadAsync(string path, Stream source, CancellationToken ct);
}

public sealed class FolioTemplateStyles(
    ITextDocumentFormatRegistry formats,
    IDocumentPasswordGate passwords,
    IStatusBarService status,
    ITextCatalog texts,
    IDiagnosticTexts diagnostics,
    ILogger<FolioTemplateStyles> log) : IFolioTemplateStyles
{
    public async Task<StyleSheet?> ReadAsync(string path, Stream source, CancellationToken ct)
    {
        var name = Path.GetFileName(path);
        using var buffer = new MemoryStream();
        await source.CopyToAsync(buffer, ct).ConfigureAwait(true);
        buffer.Position = 0;
        var (outcome, unlocked) = await passwords.UnlockAsync(buffer, name, ct).ConfigureAwait(true);
        if (outcome == UnlockOutcome.Cancelled) return null;
        if (outcome == UnlockOutcome.Unsupported || unlocked is null)
        {
            log.LogWarning("Could not load styles from {Template}: unsupported or failed decryption", name);
            status.Report(texts.Format("status.open.failed", texts["password.unsupported"]), NotificationSeverity.Error);
            return null;
        }
        using var decrypted = ReferenceEquals(unlocked.Package, buffer) ? null : unlocked.Package;
        var content = unlocked.Package;
        content.Position = 0;
        var read = await Task.Run(() => formats.Read(path, content), ct).ConfigureAwait(true);
        if (read.Succeeded && read.Value is { } template) return template.Styles;
        log.LogWarning("Could not load styles from {Template}: {Reasons}", name,
            read.Diagnostics.Count == 0 ? "no diagnostic" : string.Join("; ", read.Diagnostics.Select(diagnostic => diagnostic.ToString())));
        status.Report(texts.Format("status.open.failed",
            read.Diagnostics.FirstOrDefault() is { } first ? diagnostics.Describe(first) : string.Empty), NotificationSeverity.Error);
        return null;
    }
}
