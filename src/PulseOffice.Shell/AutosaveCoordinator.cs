using Avalonia.Threading;
using Microsoft.Extensions.Logging;
using PulseOffice.Document.Commands;
using PulseOffice.Settings;

namespace PulseOffice.Shell;

public sealed class AutosaveCoordinator : IDisposable
{
    public static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(5);

    private readonly IWorkspaceSet _workspaces;
    private readonly IDocumentRecovery _recovery;
    private readonly ISettingsService _settings;
    private readonly IRecoverySchedule _schedule;
    private readonly TimeProvider _time;
    private readonly ILogger<AutosaveCoordinator> _logger;
    private readonly DispatcherTimer _timer = new();
    private readonly Dictionary<UndoStack, WatchedDocument> _watched = new(ReferenceEqualityComparer.Instance);
    private readonly List<IDocumentWorkspace> _followed = [];
    private TimeSpan _period;
    private bool _placementQueued;
    private bool _running;

    public AutosaveCoordinator(
        IWorkspaceSet workspaces,
        IDocumentRecovery recovery,
        ISettingsService settings,
        IRecoverySchedule schedule,
        TimeProvider time,
        ILogger<AutosaveCoordinator> logger)
    {
        _workspaces = workspaces ?? throw new ArgumentNullException(nameof(workspaces));
        _recovery = recovery ?? throw new ArgumentNullException(nameof(recovery));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _schedule = schedule ?? throw new ArgumentNullException(nameof(schedule));
        _time = time ?? throw new ArgumentNullException(nameof(time));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));

        _timer.Interval = CheckInterval;
        _timer.Tick += async (_, _) => await TickAsync();

        _settings.Changed += OnSettingChanged;
        _workspaces.Changed += OnWorkspacesChanged;
        FollowWorkspaces();
        Reschedule();
    }

    private void OnWorkspacesChanged(object? sender, EventArgs e) => FollowWorkspaces();

    private void FollowWorkspaces()
    {
        foreach (var workspace in _followed) Unfollow(workspace);
        _followed.Clear();
        foreach (var workspace in _workspaces.Workspaces)
        {
            workspace.ActiveChanged += OnPlacementChanged;
            workspace.DocumentMoved += OnPlacementChanged;
            workspace.DocumentClosed += OnPlacementChanged;
            workspace.DocumentOpened += OnPlacementChanged;
            _followed.Add(workspace);
        }
    }

    private void Unfollow(IDocumentWorkspace workspace)
    {
        workspace.ActiveChanged -= OnPlacementChanged;
        workspace.DocumentMoved -= OnPlacementChanged;
        workspace.DocumentClosed -= OnPlacementChanged;
        workspace.DocumentOpened -= OnPlacementChanged;
    }

    private void OnPlacementChanged(object? sender, OpenDocument document)
    {
        if (_placementQueued) return;
        _placementQueued = true;
        Dispatcher.UIThread.Post(() => _ = RefreshPlacementsAsync(), DispatcherPriority.Background);
    }

    public async Task RefreshPlacementsAsync()
    {
        _placementQueued = false;
        try
        {
            await _recovery.RefreshPlacementsAsync().ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogWarning(ex, "Recovery placement refresh failed");
        }
    }

    private void OnSettingChanged(object? sender, SettingChangedEventArgs e)
    {
        if (e.Key == ShellSettingKeys.AutoSaveMinutes) Reschedule();
    }

    private void Reschedule()
    {
        var minutes = Math.Clamp(_settings.Get<long>(ShellSettingKeys.AutoSaveMinutes), 0L, 24L * 60L);
        _timer.Stop();
        if (minutes <= 0) return;
        _period = TimeSpan.FromMinutes(minutes);
        _timer.Start();
    }

    public async Task TickAsync()
    {
        if (_running) return;
        _running = true;

        try
        {
            var now = _time.GetUtcNow();
            var open = _workspaces.Documents.DistinctBy(document => document.History, ReferenceEqualityComparer.Instance).ToList();
            Watch(open, now);
            foreach (var document in open.Where(document => _schedule.Due(document.History, now, _period)).ToList())
            {
                if (!document.IsModified)
                {
                    _schedule.Forget(document.History);
                    continue;
                }
                try
                {
                    _schedule.Written(document.History, now);
                    await _recovery.SnapshotAsync(document).ConfigureAwait(true);
                }
                catch (Exception ex) when (ex is not OutOfMemoryException)
                {
                    _logger.LogWarning(ex, "Autosave failed for {Title}", document.Title);
                }
            }
        }
        finally
        {
            _running = false;
        }
    }

    private void Watch(IReadOnlyList<OpenDocument> open, DateTimeOffset now)
    {
        var histories = new HashSet<UndoStack>(ReferenceEqualityComparer.Instance);
        foreach (var document in open) histories.Add(document.History);
        var gone = new List<UndoStack>();
        foreach (var history in _watched.Keys)
        {
            if (!histories.Contains(history)) gone.Add(history);
        }
        foreach (var history in gone) Unwatch(history);
        foreach (var document in open)
        {
            if (_watched.ContainsKey(document.History)) continue;
            var watch = new WatchedDocument(document, ChangeHandler(document.History));
            watch.Attach();
            _watched[document.History] = watch;
            if (document.IsModified) _schedule.Changed(document.History, now);
        }
    }

    private EventHandler ChangeHandler(UndoStack history) => (_, _) => _schedule.Changed(history, _time.GetUtcNow());

    private void Unwatch(UndoStack history)
    {
        _watched[history].Detach();
        _watched.Remove(history);
        _schedule.Forget(history);
    }

    private sealed class WatchedDocument(OpenDocument document, EventHandler changed)
    {
        private readonly UndoStack _history = document.History;

        public void Attach()
        {
            _history.Changed += changed;
            _history.ChangedOutsideHistory += changed;
            document.PendingEdited += changed;
        }

        public void Detach()
        {
            _history.Changed -= changed;
            _history.ChangedOutsideHistory -= changed;
            document.PendingEdited -= changed;
        }
    }

    public void Dispose()
    {
        _settings.Changed -= OnSettingChanged;
        _workspaces.Changed -= OnWorkspacesChanged;
        foreach (var workspace in _followed) Unfollow(workspace);
        _followed.Clear();
        _timer.Stop();
        foreach (var history in _watched.Keys.ToList()) Unwatch(history);
    }
}
