using System.Runtime.CompilerServices;
using Microsoft.Extensions.Logging;
using PulseOffice.Document.Commands;
using PulseOffice.Platform;

namespace PulseOffice.Shell;

public interface IDocumentLocks
{
    void Start();

    ShareClaim? Obstacle(OpenDocument document, string path);

    void Accept(OpenDocument document, string path, ShareClaim holder);

    void ReleaseAll();
}

public sealed class DocumentLocks(
    IDocumentWorkspace workspace, IDocumentSharing sharing, IReadOnlyOnOpen opening, ITemporaryFiles temporary, IHostSystem host,
    ILogger<DocumentLocks> log) : IDocumentLocks, IDisposable
{
    private readonly Dictionary<UndoStack, Tenure> _tenures = new(ReferenceEqualityComparer.Instance);
    private readonly ConditionalWeakTable<UndoStack, Acceptance> _accepted = [];
    private readonly CanonicalPaths _canonical = new();
    private bool _started;
    private bool _ended;

    private sealed class Tenure
    {
        public HashSet<OpenDocument> Windows { get; } = new(ReferenceEqualityComparer.Instance);

        public string? Path { get; set; }

        public bool Wanted { get; set; }

        public string? Held { get; set; }
    }

    private sealed record Acceptance(string Path, ShareClaim Holder);

    public void Start()
    {
        if (_started) return;
        _started = true;
        workspace.DocumentOpened += OnOpened;
        workspace.DocumentClosed += OnClosed;
    }

    public ShareClaim? Obstacle(OpenDocument document, string path)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!Path.IsPathFullyQualified(path) || sharing.Holder(path) is not { IsMine: false } holder) return null;
        return _accepted.TryGetValue(document.History, out var accepted) && Same(accepted.Path, _canonical.Of(path)) && accepted.Holder.SameHolder(holder)
            ? null
            : holder;
    }

    public void Accept(OpenDocument document, string path, ShareClaim holder)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(holder);
        _accepted.AddOrUpdate(document.History, new Acceptance(_canonical.Of(path), holder));
    }

    public void ReleaseAll()
    {
        if (_ended) return;
        _ended = true;
        workspace.DocumentOpened -= OnOpened;
        workspace.DocumentClosed -= OnClosed;
        foreach (var tenure in _tenures.Values)
        {
            foreach (var window in tenure.Windows) window.Changed -= OnChanged;
            Release(tenure);
        }
        _tenures.Clear();
    }

    public void Dispose() => ReleaseAll();

    private void OnOpened(object? sender, OpenDocument document)
    {
        if (document.IsLoading) return;

        if (!_tenures.TryGetValue(document.History, out var tenure))
        {
            tenure = new Tenure();
            _tenures[document.History] = tenure;
            opening.Apply(document);
        }

        if (tenure.Windows.Add(document)) document.Changed += OnChanged;
        Settle(document, tenure);
    }

    private void OnClosed(object? sender, OpenDocument document)
    {
        if (!_tenures.TryGetValue(document.History, out var tenure) || !tenure.Windows.Remove(document)) return;

        document.Changed -= OnChanged;
        if (tenure.Windows.Count > 0) return;

        _tenures.Remove(document.History);
        Release(tenure);
    }

    private void OnChanged(object? sender, EventArgs e)
    {
        if (sender is OpenDocument document && _tenures.TryGetValue(document.History, out var tenure)) Settle(document, tenure);
    }

    private void Settle(OpenDocument document, Tenure tenure)
    {
        var path = document.IsHostBound ? null : document.Path;
        var wanted = path is not null && (!document.IsReadOnly || (tenure.Held is not null && document.IsModified));
        if (wanted == tenure.Wanted && string.Equals(path, tenure.Path, StringComparison.Ordinal)) return;

        Release(tenure);
        tenure.Path = path;
        tenure.Wanted = wanted;
        if (wanted && Path.IsPathFullyQualified(path!) && !temporary.Contains(path!)) Take(document, path!, tenure);
    }

    private void Take(OpenDocument document, string path, Tenure tenure)
    {
        if (sharing.Claim(path)) tenure.Held = _canonical.Of(path);
        else log.LogInformation("No lock taken for {Document}: it is held by someone else or its folder cannot be written", Path.GetFileName(path));

        if (Obstacle(document, path) is not null) opening.Apply(document);
    }

    private void Release(Tenure tenure)
    {
        if (tenure.Held is not { } held) return;

        tenure.Held = null;
        if (_tenures.Values.Any(other => other.Held is { } shared && Same(shared, held))) return;
        if (!sharing.Release(held)) log.LogInformation("The lock of {Document} was not ours any more or could not be removed", Path.GetFileName(held));
    }

    private bool Same(string left, string right) => string.Equals(left, right, host.PathComparison);
}
