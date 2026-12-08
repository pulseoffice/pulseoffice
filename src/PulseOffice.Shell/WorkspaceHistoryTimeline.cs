using PulseOffice.UI.Controls.History;

namespace PulseOffice.Shell;

public sealed class WorkspaceHistoryTimeline : IHistoryTimeline
{
    private readonly IDocumentWorkspace _workspace;
    private PulseOffice.Document.Commands.UndoStack? _watched;

    public WorkspaceHistoryTimeline(IDocumentWorkspace workspace)
    {
        _workspace = workspace ?? throw new ArgumentNullException(nameof(workspace));
        workspace.ActiveChanged += (_, _) => Watch();
        workspace.DocumentClosed += (_, _) => Watch();
        Watch();
    }

    public IReadOnlyList<string> Done => _workspace.Active?.History.DoneDescriptions ?? [];

    public IReadOnlyList<string> Undone => _workspace.Active?.History.UndoneDescriptions ?? [];

    public event EventHandler? Changed;

    public void GoTo(int doneCount)
    {
        if (_workspace.Active?.History is not { } history) return;
        var current = history.DoneDescriptions.Count;
        if (doneCount < current) history.Undo(current - doneCount);
        else if (doneCount > current) history.Redo(doneCount - current);
    }

    private void Watch()
    {
        var history = _workspace.Active?.History;
        if (!ReferenceEquals(history, _watched))
        {
            if (_watched is not null) _watched.Changed -= OnHistoryChanged;
            _watched = history;
            if (history is not null) history.Changed += OnHistoryChanged;
        }
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void OnHistoryChanged(object? sender, EventArgs e) => Changed?.Invoke(this, EventArgs.Empty);
}
