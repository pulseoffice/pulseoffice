using PulseOffice.Formats;
using PulseOffice.Sheets.Engine.Operations;

namespace PulseOffice.Sheets.UI;

public enum WorkbookLinkState { Updated, Missing, Unreadable }

public interface IWorkbookLinkRefresh
{
    string PathOf(string target, string? documentPath);

    bool Exists(string target, string? documentPath);

    Task<WorkbookLinkState> RefreshAsync(Workbook workbook, string target, string? documentPath, CancellationToken ct);
}

public sealed class LedgerWorkbookLinkRefresh(
    ISpreadsheetFormatRegistry formats,
    IExternalBookLinks links,
    PulseOffice.Shell.IDocumentWorkspace workspace,
    PulseOffice.Platform.IHostSystem host) : IWorkbookLinkRefresh
{
    public string PathOf(string target, string? documentPath)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (Uri.TryCreate(target, UriKind.Absolute, out var uri) && uri.IsFile) return uri.LocalPath;
        if (Path.IsPathRooted(target)) return Path.GetFullPath(target);
        var folder = documentPath is { Length: > 0 } ? Path.GetDirectoryName(documentPath) : null;
        return folder is null ? Path.GetFullPath(target) : Path.GetFullPath(Path.Combine(folder, target));
    }

    public bool Exists(string target, string? documentPath) => Open(PathOf(target, documentPath)) is not null || File.Exists(PathOf(target, documentPath));

    public async Task<WorkbookLinkState> RefreshAsync(Workbook workbook, string target, string? documentPath, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        var path = PathOf(target, documentPath);
        var source = Open(path);
        if (source is null)
        {
            if (!File.Exists(path)) return WorkbookLinkState.Missing;
            try
            {
                var read = await Task.Run(() =>
                {
                    using var stream = File.OpenRead(path);
                    return formats.Read(path, stream);
                }, ct).ConfigureAwait(true);
                source = read is { Succeeded: true, Value: { } value } ? value : null;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                source = null;
            }
        }
        if (source is null) return WorkbookLinkState.Unreadable;
        links.Update(workbook, target, source);
        return WorkbookLinkState.Updated;
    }

    private Workbook? Open(string path) =>
        workspace.Documents.FirstOrDefault(document => document.Path is { Length: > 0 } open && document.Model is Workbook
            && string.Equals(Path.GetFullPath(open), path, host.PathComparison))?.Model as Workbook;
}
