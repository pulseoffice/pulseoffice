using System.Runtime.CompilerServices;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using PulseOffice.Foundation.Modules;
using PulseOffice.Platform;
using PulseOffice.Settings;

namespace PulseOffice.Shell;

public sealed record RecoveryOwner(int ProcessId, DateTimeOffset Started);

public sealed record RecoverySnapshot(
    string Id, ModuleKind Module, string Title, string? OriginalPath, DateTimeOffset SavedAt, bool ReadOnly = false,
    RecoveryOwner? Owner = null, int? TabOrder = null, bool Active = false)
{
    public FileStamp? FileStamp { get; init; }

    [System.Text.Json.Serialization.JsonIgnore]
    public string DataFileName => Id + ".data";

    [System.Text.Json.Serialization.JsonIgnore]
    public string LegacyDataFileName => Id + ".dati";
}

public interface IRecoveryCapture
{
    Task WriteAsync(Stream destination, CancellationToken ct = default);
}

public interface IDocumentSnapshotProvider
{
    ModuleKind Module { get; }

    IRecoveryCapture Capture(OpenDocument document);

    Task<OpenDocument?> RestoreAsync(Stream source, string title, CancellationToken ct = default);
}

public interface IDocumentRecovery
{
    IReadOnlyList<RecoverySnapshot> Pending { get; }

    Task SnapshotAsync(OpenDocument document, CancellationToken ct = default);

    Task WhenIdleAsync();

    Task RefreshPlacementsAsync(CancellationToken ct = default) => Task.CompletedTask;

    Task<OpenDocument?> RestoreAsync(RecoverySnapshot snapshot, CancellationToken ct = default);

    void Discard(string id);

    void DiscardFor(OpenDocument document);

    void DiscardAll();

    void DiscardSession();
}

public sealed class DocumentRecovery : IDocumentRecovery
{
    private readonly IReadOnlyList<IDocumentSnapshotProvider> _providers;
    private readonly ILogger<DocumentRecovery> _logger;
    private readonly string _directory;
    private readonly Dictionary<PulseOffice.Document.Commands.UndoStack, string> _identifiers = new(ReferenceEqualityComparer.Instance);
    private readonly ConditionalWeakTable<PulseOffice.Document.Commands.UndoStack, StrongBox<int>> _discards = [];
    private readonly IDocumentPasswordGate? _passwords;
    private readonly IPrivateFiles _privateFiles;
    private readonly IRecoveryOwnership _ownership;
    private readonly IRecoveryPlacement? _placement;
    private readonly RecoveryOwner _owner;
    private readonly Dictionary<string, WrittenSnapshot> _written = new(StringComparer.Ordinal);
    private readonly Lock _queueGate = new();
    private Task _queueTail = Task.CompletedTask;

    public DocumentRecovery(
        IEnumerable<IDocumentSnapshotProvider> providers,
        ILogger<DocumentRecovery> logger,
        string directory,
        IDocumentPasswordGate? passwords = null,
        IPrivateFiles? privateFiles = null,
        IRecoveryOwnership? ownership = null,
        IRecoveryPlacement? placement = null)
    {
        _placement = placement;
        _ownership = ownership ?? new ProcessRecoveryOwnership();
        _owner = _ownership.Current;
        _passwords = passwords;
        _privateFiles = privateFiles ?? new PrivateFilesFactory().Create();
        _providers = [.. providers];
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _directory = directory;

        Pending = Read();
    }

    public IReadOnlyList<RecoverySnapshot> Pending { get; private set; }

    public Task SnapshotAsync(OpenDocument document, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(document);

        lock (_queueGate)
        {
            var previous = _queueTail;
            var next = SnapshotAfterAsync(previous, document, Discards(document), ct);
            _queueTail = next;
            return next;
        }
    }

    public Task WhenIdleAsync()
    {
        lock (_queueGate) return _queueTail.ContinueWith(_ => { }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
    }

    public Task RefreshPlacementsAsync(CancellationToken ct = default)
    {
        if (_placement is null) return Task.CompletedTask;

        lock (_queueGate)
        {
            var previous = _queueTail;
            var next = RefreshPlacementsAfterAsync(previous, ct);
            _queueTail = next;
            return next;
        }
    }

    private async Task RefreshPlacementsAfterAsync(Task previous, CancellationToken ct)
    {
        await previous.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing | ConfigureAwaitOptions.ContinueOnCapturedContext);
        foreach (var (id, written) in _written.ToList())
        {
            if (!_identifiers.TryGetValue(written.Document.History, out var current) || current != id)
            {
                _written.Remove(id);
                continue;
            }

            var place = _placement!.PlaceOf(written.Document);
            var placed = written.Snapshot with { TabOrder = place?.TabOrder, Active = place?.Active ?? false };
            if (placed == written.Snapshot) continue;

            try
            {
                await Task.Run(() => WritePrivateAsync(
                    Path.Combine(_directory, id + ".json"), JsonSerializer.SerializeToUtf8Bytes(placed), ct), ct).ConfigureAwait(true);
                _written[id] = written with { Snapshot = placed };
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _logger.LogWarning(ex, "Recovery placement not updated for {Title}", placed.Title);
            }
        }
    }

    private sealed record WrittenSnapshot(OpenDocument Document, RecoverySnapshot Snapshot);

    private int Discards(OpenDocument document) => _discards.TryGetValue(document.History, out var count) ? count.Value : 0;

    private async Task SnapshotAfterAsync(Task previous, OpenDocument document, int discardsWhenAsked, CancellationToken ct)
    {
        await previous.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing | ConfigureAwaitOptions.ContinueOnCapturedContext);
        if (Discards(document) != discardsWhenAsked) return;
        await WriteSnapshotAsync(document, ct).ConfigureAwait(true);
    }

    private async Task WriteSnapshotAsync(OpenDocument document, CancellationToken ct)
    {
        var provider = _providers.FirstOrDefault(p => p.Module == document.Module);
        if (provider is null) return;

        if (!_identifiers.TryGetValue(document.History, out var id))
            _identifiers[document.History] = id = Guid.NewGuid().ToString("N");

        var place = _placement?.PlaceOf(document);
        var snapshot = new RecoverySnapshot(
            id, document.Module, document.Title, document.Path, DateTimeOffset.Now, document.IsReadOnly, _owner)
        {
            TabOrder = place?.TabOrder,
            Active = place?.Active ?? false,
            FileStamp = document.Stamp,
        };

        try
        {
            var capture = provider.Capture(document);
            var protection = document.Protection;
            var outcome = await Task.Run(() => PersistAsync(snapshot, capture, protection, ct), ct).ConfigureAwait(true);

            if (outcome == PersistOutcome.Unprotectable)
            {
                _logger.LogWarning("Recovery snapshot skipped for {Title}: the document is password protected and the snapshot cannot be encrypted", snapshot.Title);
                Discard(id);
                return;
            }

            if (!_identifiers.TryGetValue(document.History, out var current) || current != id) Discard(id);
            else _written[id] = new WrittenSnapshot(document, snapshot);
        }
        catch (Exception ex) when (ex is not OperationCanceledException and not OutOfMemoryException)
        {
            _logger.LogWarning(ex, "Recovery snapshot failed for {Title}", snapshot.Title);
        }
    }

    private enum PersistOutcome
    {
        Written,
        Unprotectable,
    }

    private async Task<PersistOutcome> PersistAsync(
        RecoverySnapshot snapshot, IRecoveryCapture capture, PulseOffice.Formats.Packaging.Encryption.OdfProtection? protection, CancellationToken ct)
    {
        var data = Path.Combine(_directory, snapshot.DataFileName);
        var temporary = data + ".tmp";

        try
        {
            PrivateDirectory();

            using var plain = new MemoryStream();
            await capture.WriteAsync(plain, ct).ConfigureAwait(false);
            plain.Position = 0;

            if (protection is not null)
            {
                if (_passwords is null || !_passwords.CanProtect(plain, protection)) return PersistOutcome.Unprotectable;

                using var encrypted = _passwords.Protect(plain, protection);
                await WritePrivateAsync(temporary, encrypted.ToArray(), ct).ConfigureAwait(false);
            }
            else
            {
                await WritePrivateAsync(temporary, plain.GetBuffer().AsMemory(0, (int)plain.Length), ct).ConfigureAwait(false);
            }

            File.Move(temporary, data, overwrite: true);

            await WritePrivateAsync(
                Path.Combine(_directory, snapshot.Id + ".json"),
                JsonSerializer.SerializeToUtf8Bytes(snapshot),
                ct).ConfigureAwait(false);

            return PersistOutcome.Written;
        }
        finally
        {
            TryDelete(temporary);
        }
    }

    public async Task<OpenDocument?> RestoreAsync(RecoverySnapshot snapshot, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        var provider = _providers.FirstOrDefault(p => p.Module == snapshot.Module);
        if (provider is null) return null;

        if (StoredData(snapshot) is not { } data) return null;

        try
        {
            var buffer = new MemoryStream(await File.ReadAllBytesAsync(data, ct).ConfigureAwait(true));
            PulseOffice.Formats.Packaging.Encryption.OdfProtection? protection = null;
            if (_passwords is not null)
            {
                var (outcome, unlocked) = await _passwords.UnlockAsync(buffer, snapshot.Title, snapshot.Module, ct).ConfigureAwait(true);
                if (outcome != UnlockOutcome.Unlocked || unlocked is null) return null;
                buffer = unlocked.Package;
                protection = unlocked.Protection;
            }

            await using var stream = buffer;
            var document = await provider.RestoreAsync(stream, snapshot.Title, ct).ConfigureAwait(true);
            if (document is not null) document.Protection = protection;

            if (document is not null && !string.IsNullOrEmpty(snapshot.OriginalPath))
            {
                document.RestoreLocation(snapshot.OriginalPath);
                document.Stamp = snapshot.FileStamp;
            }

            if (document is null) return null;

            document.IsReadOnly = snapshot.ReadOnly;
            document.MarkModified();
            _identifiers[document.History] = snapshot.Id;
            Pending = [.. Pending.Where(s => s.Id != snapshot.Id)];

            return document;
        }
        catch (Exception ex) when (ex is not OperationCanceledException and not OutOfMemoryException)
        {
            _logger.LogWarning(ex, "Unreadable recovery snapshot: {Id}", snapshot.Id);
            return null;
        }
    }

    public void Discard(string id)
    {
        if (!IsIdentifier(id)) return;

        foreach (var path in new[]
                 {
                     Path.Combine(_directory, id + ".json"),
                     Path.Combine(_directory, id + ".data"),
                     Path.Combine(_directory, id + ".dati"),
                 })
            TryDelete(path);

        Pending = [.. Pending.Where(s => s.Id != id)];
        _written.Remove(id);
    }

    private string? StoredData(RecoverySnapshot snapshot) =>
        new[] { snapshot.DataFileName, snapshot.LegacyDataFileName }
            .Select(name => Path.Combine(_directory, name))
            .FirstOrDefault(File.Exists);

    public void DiscardFor(OpenDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        _discards.GetOrCreateValue(document.History).Value++;
        if (!_identifiers.Remove(document.History, out var id)) return;
        Discard(id);
    }

    public void DiscardAll()
    {
        foreach (var snapshot in Pending.ToList()) Discard(snapshot.Id);

        DiscardSession();
    }

    public void DiscardSession()
    {
        foreach (var history in _identifiers.Keys.ToList()) _discards.GetOrCreateValue(history).Value++;
        foreach (var id in _identifiers.Values.ToList()) Discard(id);
        _identifiers.Clear();
    }

    private IReadOnlyList<RecoverySnapshot> Read()
    {
        string[] files;
        try
        {
            if (!Directory.Exists(_directory)) return [];
            files = Directory.GetFiles(_directory, "*.json");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "Unreadable recovery directory: {Directory}", _directory);
            return [];
        }

        var found = new List<RecoverySnapshot>();

        foreach (var file in files)
        {
            try
            {
                var snapshot = JsonSerializer.Deserialize<RecoverySnapshot>(File.ReadAllText(file));

                if (snapshot is not null && IsIdentifier(snapshot.Id) && snapshot.Title is not null
                    && StoredData(snapshot) is not null
                    && !HeldByAnotherRunningInstance(snapshot))
                    found.Add(snapshot);
            }
            catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or NotSupportedException)
            {
                _logger.LogWarning(ex, "Unreadable recovery manifest: {File}", file);
            }
        }

        return [.. found.OrderBy(s => s.TabOrder ?? int.MaxValue).ThenByDescending(s => s.SavedAt)];
    }

    private bool HeldByAnotherRunningInstance(RecoverySnapshot snapshot) =>
        snapshot.Owner is { } owner && owner != _owner && _ownership.IsAlive(owner);

    private bool IsIdentifier(string? id) =>
        id is { Length: 32 } && id.All(Uri.IsHexDigit);

    private void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path)) File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "Could not delete {Path}", path);
        }
    }

    private void PrivateDirectory() => _privateFiles.CreateFolder(_directory);

    private async Task WritePrivateAsync(string path, ReadOnlyMemory<byte> content, CancellationToken ct)
    {
        await using var stream = _privateFiles.Open(path, FileMode.Create);
        await stream.WriteAsync(content, ct).ConfigureAwait(false);
    }
}
