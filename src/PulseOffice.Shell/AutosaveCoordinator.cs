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
    private readonly Dictionary<UndoStack, EventHandler> _watched = new(ReferenceEqualityComparer.Instance);
    private TimeSpan _period;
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
        Reschedule();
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
        var histories = open.Select(document => document.History).ToHashSet(ReferenceEqualityComparer.Instance);
        foreach (var gone in _watched.Keys.Where(history => !histories.Contains(history)).ToList()) Unwatch(gone);
        foreach (var document in open.Where(document => !_watched.ContainsKey(document.History)))
        {
            var history = document.History;
            EventHandler changed = (_, _) => _schedule.Changed(history, _time.GetUtcNow());
            history.Changed += changed;
            history.ChangedOutsideHistory += changed;
            _watched[history] = changed;
            document.PendingEdited += (_, _) => _schedule.Changed(history, _time.GetUtcNow());
            if (document.IsModified) _schedule.Changed(history, now);
        }
    }

    private void Unwatch(UndoStack history)
    {
        var changed = _watched[history];
        history.Changed -= changed;
        history.ChangedOutsideHistory -= changed;
        _watched.Remove(history);
        _schedule.Forget(history);
    }

    public void Dispose()
    {
        _settings.Changed -= OnSettingChanged;
        _timer.Stop();
        foreach (var history in _watched.Keys.ToList()) Unwatch(history);
    }
}
