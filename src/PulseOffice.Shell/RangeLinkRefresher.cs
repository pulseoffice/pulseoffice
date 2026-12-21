using System.Runtime.CompilerServices;
using Avalonia.Threading;
using Microsoft.Extensions.Logging;
using PulseOffice.Document.Commands;
using PulseOffice.Document.Embedding;
using PulseOffice.Exchange;
using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Shell;

public interface IRangeLinkHost
{
    ModuleKind Module { get; }

    string UpdateCommand { get; }

    IReadOnlyList<LinkedRange> Links(object model);

    bool CanRefresh(OpenDocument document, LinkedRange range);

    void Apply(OpenDocument document, IReadOnlyList<RangeLinkReading> readings);
}

public interface IRangeLinkApprovals
{
    void Approve(OpenDocument? document, IEnumerable<SheetRangeLink> links);
}

public sealed class RangeLinkRefresher(
    IDocumentWorkspace workspace,
    IEnumerable<IRangeLinkHost> hosts,
    ISheetRangeLinkReader reader,
    IRangeLinkConsents consents,
    IDialogService dialogs,
    ISlideShowActivity shows,
    IStatusBarService status,
    ITextCatalog texts,
    TimeProvider clock,
    ILogger<RangeLinkRefresher> logger) : IRangeLinkApprovals
{
    private readonly TimeSpan _beat = TimeSpan.FromSeconds(15);
    private readonly ConditionalWeakTable<UndoStack, Watch> _watches = [];
    private DispatcherTimer? _timer;
    private bool _running;

    private sealed class LinkState
    {
        public DateTimeOffset? Checked { get; set; }

        public string? Stamp { get; set; }

        public bool Failed { get; set; }
    }

    private sealed class Watch
    {
        public List<SheetRangeLink> Approved { get; } = [];

        public string? RememberedPath { get; set; }

        public Dictionary<(string Id, string Source, string Sheet, string Range), LinkState> States { get; } = [];

        public LinkState Of(LinkedRange range)
        {
            var key = (range.Id, range.Link.Source, range.Link.Sheet, range.Link.Range);
            if (!States.TryGetValue(key, out var state)) States[key] = state = new LinkState();
            return state;
        }

        public bool Approves(SheetRangeLink link) => Approved.Any(link.SameTarget);
    }

    public void Start()
    {
        if (_timer is not null) return;
        workspace.DocumentOpened += (_, document) => Greet(document);
        workspace.DocumentClosed += (_, document) => Remember(document);
        _timer = new DispatcherTimer { Interval = _beat };
        _timer.Tick += async (_, _) => await TickAsync(CancellationToken.None).ConfigureAwait(true);
        _timer.Start();
    }

    public void Greet(OpenDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (Host(document) is not { } host || document.Model is not { } model) return;
        var links = host.Links(model).Select(range => range.Link).ToList();
        if (links.Count == 0) return;
        var watch = _watches.GetOrCreateValue(document.History);
        if (document.Path is { Length: > 0 } path)
        {
            watch.Approved.AddRange(links.Where(link => consents.Holds(path, link)));
            watch.RememberedPath = path;
        }
        if (document.IsReadOnly || links.All(link => link.Refresh.IsAutomatic && watch.Approves(link))) return;
        status.Report(texts["links.range.ask"], NotificationSeverity.Warning, new CommandNotificationAction(host.UpdateCommand, "links.range.askUpdate"));
    }

    public void Approve(OpenDocument? document, IEnumerable<SheetRangeLink> links)
    {
        ArgumentNullException.ThrowIfNull(links);
        if (document is null) return;
        var watch = _watches.GetOrCreateValue(document.History);
        foreach (var link in links)
        {
            watch.Approved.RemoveAll(link.SameTarget);
            watch.Approved.Add(link);
        }
        watch.RememberedPath = null;
        Remember(document);
    }

    public async Task TickAsync(CancellationToken ct)
    {
        if (_running) return;
        _running = true;
        try
        {
            foreach (var document in workspace.Documents.DistinctBy(document => document.History).ToList())
            {
                if (Paused) return;
                Remember(document);
                await RefreshAsync(document, ct).ConfigureAwait(true);
            }
        }
        catch (OperationCanceledException)
        {
            logger.LogInformation("The automatic refresh of linked ranges was cancelled");
        }
        finally
        {
            _running = false;
        }
    }

    private bool Paused => dialogs.IsDialogOpen || shows.IsRunning;

    private IRangeLinkHost? Host(OpenDocument document) =>
        document.IsLoading ? null : hosts.FirstOrDefault(host => host.Module == document.Module);

    private bool Changeable(OpenDocument document) =>
        workspace.Documents.Contains(document) && !document.IsReadOnly && !document.History.CanRedo;

    private void Remember(OpenDocument document)
    {
        if (document.Path is not { Length: > 0 } path || !_watches.TryGetValue(document.History, out var watch) || watch.RememberedPath == path) return;
        watch.RememberedPath = path;
        if (watch.Approved.Count > 0) consents.Grant(path, watch.Approved);
    }

    private async Task RefreshAsync(OpenDocument document, CancellationToken ct)
    {
        if (Host(document) is not { } host || document.Model is not { } model || !Changeable(document) || !_watches.TryGetValue(document.History, out var watch)) return;
        var now = clock.GetUtcNow();
        var due = new List<LinkedRange>();
        foreach (var range in host.Links(model).Where(range => range.Link.Refresh.IsAutomatic && watch.Approves(range.Link)))
        {
            var state = watch.Of(range);
            if (!IsDue(range.Link.Refresh, state, now) || !host.CanRefresh(document, range)) continue;
            var stamp = reader.Stamp(range.Link.Source);
            if (stamp is not null && stamp == state.Stamp) state.Checked = now;
            else due.Add(range);
        }
        if (due.Count == 0) return;

        var stamps = due.Select(range => range.Link.Source).Distinct(StringComparer.Ordinal).ToDictionary(source => source, reader.Stamp, StringComparer.Ordinal);
        var readings = await ReadAsync(due, ct).ConfigureAwait(true);
        if (Paused || !Changeable(document)) return;

        var current = host.Links(model);
        var fresh = readings.Where(reading => current.Contains(reading.Range) && host.CanRefresh(document, reading.Range)).ToList();
        if (fresh.Where(reading => reading.IsNew).ToList() is { Count: > 0 } changed) host.Apply(document, changed);
        foreach (var reading in fresh)
        {
            var state = watch.Of(reading.Range);
            (state.Checked, state.Stamp, state.Failed) = (now, stamps[reading.Range.Link.Source], false);
        }
        Report(watch, due.Where(range => current.Contains(range) && readings.All(reading => reading.Range != range)).ToList(), now);
    }

    private async Task<IReadOnlyList<RangeLinkReading>> ReadAsync(IReadOnlyList<LinkedRange> due, CancellationToken ct)
    {
        try
        {
            return await reader.ReadAsync(due, ct).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not (OutOfMemoryException or OperationCanceledException))
        {
            logger.LogWarning(ex, "Reading the source of linked ranges failed");
            return [];
        }
    }

    private bool IsDue(RangeLinkRefresh refresh, LinkState state, DateTimeOffset now) =>
        state.Checked is not { } last || refresh.Update == RangeLinkUpdate.Periodic && now - last >= TimeSpan.FromMinutes(refresh.Minutes);

    private void Report(Watch watch, List<LinkedRange> failed, DateTimeOffset now)
    {
        var news = new List<string>();
        foreach (var range in failed)
        {
            var state = watch.Of(range);
            if (!state.Failed) news.Add($"{range.Link.Sheet}!{range.Link.Range} ({Path.GetFileName(range.Link.Source)})");
            (state.Checked, state.Stamp, state.Failed) = (now, null, true);
        }
        if (news.Count == 0) return;
        logger.LogWarning("{Count} linked ranges could not be refreshed", news.Count);
        status.Report(texts.Format("links.range.missing", string.Join(", ", news)), NotificationSeverity.Warning);
    }
}
