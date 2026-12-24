using System.Runtime.CompilerServices;
using Avalonia.Threading;
using PulseOffice.Localization;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Shell;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Sheets.UI;

public sealed class LedgerWorkbookLinkWatcher(
    IDocumentWorkspace workspace,
    IExternalBookLinks links,
    IWorkbookLinkRefresh refresh,
    IActiveSheetContext context,
    IStatusBarService status,
    ITextCatalog texts,
    PulseOffice.Platform.IHostSystem host,
    IWorkbookLinkConsents consents) : IDisposable
{
    private sealed class Watched(StringComparer paths)
    {
        public bool Consented { get; set; }

        public bool Pending { get; set; }

        public HashSet<string> Tried { get; } = new(paths);
    }

    private readonly ConditionalWeakTable<OpenDocument, Watched> _watched = [];
    private bool _started;

    public void Start()
    {
        if (_started) return;
        _started = true;
        workspace.DocumentOpened += Opened;
    }

    private void Opened(object? sender, OpenDocument document)
    {
        if (document.Model is not Workbook workbook || _watched.TryGetValue(document, out _)) return;
        var uses = links.Uses(workbook);
        var watched = new Watched(StringComparer.FromComparison(host.PathComparison)) { Consented = uses.Count == 0 };
        foreach (var use in uses) watched.Tried.Add(use.Target);
        _watched.Add(document, watched);
        document.History.Changed += (_, _) => Schedule(document, watched);
        document.Changed += (_, _) => SavedMaybe(document);
        var updates = workbook.ExternalBooks.Updates;
        if (uses.Count == 0 || updates == WorkbookLinkUpdates.Never) return;
        if (updates == WorkbookLinkUpdates.Always && consents.Holds(document.Path, uses.Select(use => use.Target)))
        {
            watched.Consented = true;
            _ = RefreshAsync(document, [.. uses.Select(use => use.Target)], false);
            return;
        }
        status.Report(new Notification(texts.Format("workbookLinks.onOpen", uses.Count), NotificationSeverity.Warning,
                new CallbackNotificationAction("workbookLinks.update", () =>
                {
                    watched.Consented = true;
                    if (workbook.ExternalBooks.Updates == WorkbookLinkUpdates.Always) consents.Grant(document.Path, links.Uses(workbook).Select(use => use.Target));
                    _ = RefreshAsync(document, [.. links.Uses(workbook).Select(use => use.Target)], true);
                }))
            { Origin = document });
    }

    private void Schedule(OpenDocument document, Watched watched)
    {
        if (!watched.Consented || watched.Pending) return;
        watched.Pending = true;
        Dispatcher.UIThread.Post(() =>
        {
            watched.Pending = false;
            if (document.Model is not Workbook workbook || !workspace.Documents.Contains(document)) return;
            var fresh = links.Uses(workbook).Select(use => use.Target).Where(watched.Tried.Add).ToList();
            if (fresh.Count > 0) _ = RefreshAsync(document, fresh, false);
        }, DispatcherPriority.Background);
    }

    private void SavedMaybe(OpenDocument saved)
    {
        if (saved.IsModified || saved.Path is not { Length: > 0 } path || saved.Model is not Workbook) return;
        var full = Path.GetFullPath(path);
        foreach (var document in workspace.Documents.Where(document => !ReferenceEquals(document, saved) && document.Model is Workbook))
        {
            if (!_watched.TryGetValue(document, out var watched) || !watched.Consented) continue;
            var workbook = (Workbook)document.Model!;
            var targets = links.Uses(workbook).Select(use => use.Target)
                .Where(target => string.Equals(refresh.PathOf(target, document.Path), full, host.PathComparison)).ToList();
            if (targets.Count > 0) _ = RefreshAsync(document, targets, false);
        }
    }

    private async Task RefreshAsync(OpenDocument document, IReadOnlyList<string> targets, bool announce)
    {
        if (document.Model is not Workbook workbook || document.IsReadOnly) return;
        if (document.Path is { Length: > 0 } path && Path.GetDirectoryName(path) is { Length: > 0 } folder && links.Localize(workbook, folder, host.PathComparison) > 0)
            targets = [.. targets.Select(target => Path.IsPathRooted(target) && string.Equals(Path.GetDirectoryName(Path.GetFullPath(target)), Path.GetFullPath(folder), host.PathComparison) ? Path.GetFileName(target) : target).Distinct(StringComparer.FromComparison(host.PathComparison))];
        var updated = new List<string>();
        var failed = new List<string>();
        foreach (var target in targets)
        {
            var state = await refresh.RefreshAsync(workbook, target, document.Path, CancellationToken.None).ConfigureAwait(true);
            (state == WorkbookLinkState.Updated ? updated : failed).Add(target);
        }
        if (updated.Count > 0)
        {
            document.History.ApplyOutsideHistory(() => (document.View as LedgerView)?.Engine.RecalculateAll());
            if (ReferenceEquals(context.Workbook, workbook)) context.RequestRefresh();
        }
        if (failed.Count > 0) status.Report(texts.Format("workbookLinks.unreadable", string.Join(", ", failed)), NotificationSeverity.Warning);
        else if (announce && updated.Count > 0) status.Report(texts.Format("workbookLinks.updated", string.Join(", ", updated)), NotificationSeverity.Success);
    }

    public void Dispose() => workspace.DocumentOpened -= Opened;
}
