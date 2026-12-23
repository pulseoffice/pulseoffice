using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Platform.Storage;
using Microsoft.Extensions.Logging;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Notifications;

namespace PulseOffice.Shell;

public interface IDocumentArrivals
{
    IReadOnlyList<string> Openable(IEnumerable<string?> candidates);

    Task OpenAsync(IEnumerable<string?> candidates, CancellationToken ct = default);

    Task OpenActivatedAsync(IEnumerable<string?> candidates, CancellationToken ct = default);

    void ExpectStartup(IEnumerable<string?> candidates);

    Task OpenStartupAsync(CancellationToken ct = default);

    bool StartupPending { get; }

    void AcceptDrops(Window window);
}

public sealed class DocumentArrivals(
    IDocumentOpenRouter router, TimeProvider time, INotificationCenter notifications, ITextCatalog texts, ILogger<DocumentArrivals> logger, IModalQuiet quiet)
    : IDocumentArrivals, IDisposable
{
    private readonly List<string> _refusedAtStartup = [];

    private readonly SemaphoreSlim _sequence = new(1, 1);

    private readonly HashSet<string> _startup = new(StringComparer.Ordinal);

    private static readonly TimeSpan RepeatedStartupDelivery = TimeSpan.FromSeconds(5);

    private readonly HashSet<string> _deliveredAtStartup = new(StringComparer.Ordinal);

    private long _startupDeliveredAt;

    public void ExpectStartup(IEnumerable<string?> candidates)
    {
        var arguments = candidates.ToList();
        foreach (var path in Openable(arguments)) _startup.Add(path);
        _refusedAtStartup.AddRange(Refused(arguments));
    }

    public bool StartupPending => _startup.Count > 0;

    public Task OpenStartupAsync(CancellationToken ct = default)
    {
        var pending = _startup.ToList();
        _startup.Clear();
        foreach (var path in pending) _deliveredAtStartup.Add(path);
        _startupDeliveredAt = time.GetTimestamp();
        Report(_refusedAtStartup);
        _refusedAtStartup.Clear();
        return OpenPathsAsync(pending, ct);
    }

    public void Dispose() => _sequence.Dispose();

    public IReadOnlyList<string> Openable(IEnumerable<string?> candidates)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        return [.. candidates
            .OfType<string>()
            .Where(candidate => candidate.Length > 0 && !candidate.StartsWith('-'))
            .Select(Path.GetFullPath)
            .Where(File.Exists)
            .Where(router.CanOpen)
            .Distinct(StringComparer.Ordinal)];
    }

    private IEnumerable<string> Refused(IEnumerable<string?> candidates) =>
        candidates.OfType<string>()
            .Where(candidate => candidate.Length > 0 && !candidate.StartsWith('-'))
            .Select(Path.GetFullPath)
            .Where(path => !File.Exists(path) || !router.CanOpen(path))
            .Distinct(StringComparer.Ordinal);

    private void Report(IEnumerable<string> refused)
    {
        foreach (var path in refused)
        {
            var missing = !File.Exists(path);
            logger.LogWarning("Arrived document {Path} not opened: {Reason}", path, missing ? "file not found" : "unsupported file type");
            notifications.Post(new Notification(
                texts.Format(missing ? "shell.arrivals.missing" : "shell.arrivals.unsupported", Path.GetFileName(path)),
                NotificationSeverity.Warning));
        }
    }

    public async Task OpenAsync(IEnumerable<string?> candidates, CancellationToken ct = default)
    {
        var arguments = candidates.ToList();
        Report(Refused(arguments));
        var paths = Openable(arguments);
        foreach (var path in paths) _startup.Remove(path);
        await OpenPathsAsync(paths, ct).ConfigureAwait(true);
    }

    public Task OpenActivatedAsync(IEnumerable<string?> candidates, CancellationToken ct = default)
    {
        var arguments = candidates.ToList();
        Report(Refused(arguments));
        var paths = Openable(arguments);
        if (time.GetElapsedTime(_startupDeliveredAt) > RepeatedStartupDelivery) _deliveredAtStartup.Clear();
        return OpenAsync(paths.Where(path => !_deliveredAtStartup.Remove(path)).ToList(), ct);
    }

    private async Task OpenPathsAsync(IReadOnlyList<string> paths, CancellationToken ct)
    {
        if (paths.Count == 0) return;
        await _sequence.WaitAsync(ct).ConfigureAwait(true);
        try
        {
            foreach (var path in paths)
            {
                try
                {
                    await quiet.WaitAsync(ct).ConfigureAwait(true);
                    logger.LogInformation("Opening arrived document {Path}", path);
                    await router.OpenAsync(path, ct).ConfigureAwait(true);
                }
                catch (Exception failure) when (failure is not OutOfMemoryException and not OperationCanceledException)
                {
                    logger.LogError(failure, "Opening arrived document {Path} failed", path);
                    notifications.Post(new Notification(texts.Format("shell.arrivals.failed", Path.GetFileName(path)), NotificationSeverity.Error));
                }
            }
        }
        finally
        {
            _sequence.Release();
        }
    }

    public void AcceptDrops(Window window)
    {
        ArgumentNullException.ThrowIfNull(window);
        DragDrop.SetAllowDrop(window, true);
        window.AddHandler(DragDrop.DragOverEvent, (_, e) =>
        {
            if (e.Handled) return;
            e.DragEffects = Openable(Paths(e)).Count > 0 ? DragDropEffects.Copy : DragDropEffects.None;
        });
        window.AddHandler(DragDrop.DropEvent, async (_, e) =>
        {
            if (e.Handled) return;
            var paths = Openable(Paths(e));
            if (paths.Count == 0) return;
            e.Handled = true;
            await OpenAsync(paths).ConfigureAwait(true);
        });
    }

    private IEnumerable<string?> Paths(DragEventArgs e) =>
        e.DataTransfer.TryGetFiles() is { } files ? files.Select(file => file.TryGetLocalPath()) : [];
}
