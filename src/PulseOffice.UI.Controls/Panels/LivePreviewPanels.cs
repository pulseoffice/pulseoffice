using PulseOffice.Document.Commands;

namespace PulseOffice.UI.Controls.Panels;

public interface ILivePreviewPanels
{
    Task<T?> EditAsync<T>(UndoStack history, string key, string description, ILivePreviewContent view, Action<T> preview,
        CancellationToken ct, string? returnTo = null) where T : class;
}

public sealed class LivePreviewPanels(ISidePanelDialogs panels) : ILivePreviewPanels
{
    public async Task<T?> EditAsync<T>(UndoStack history, string key, string description, ILivePreviewContent view, Action<T> preview,
        CancellationToken ct, string? returnTo = null) where T : class
    {
        ArgumentNullException.ThrowIfNull(history);
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(preview);
        var session = new LivePreviewSession(history, description);
        void OnChanged(object? sender, EventArgs e)
        {
            if (view.PreviewResult() is T value) session.Show(() => preview(value));
        }
        view.PreviewChanged += OnChanged;
        try
        {
            return await panels.ShowAsync<T>(key, view, ct, returnTo).ConfigureAwait(true);
        }
        finally
        {
            view.PreviewChanged -= OnChanged;
            session.Revert();
        }
    }
}

public sealed class LivePreviewSession(UndoStack history, string description)
{
    private object? _shown;

    public bool Showing => _shown is not null;

    public void Show(Action apply)
    {
        ArgumentNullException.ThrowIfNull(apply);
        Revert();
        var before = history.StatePoint;
        using (history.BeginTransaction(description)) apply();
        _shown = ReferenceEquals(history.StatePoint, before) ? null : history.StatePoint;
    }

    public void Revert()
    {
        if (_shown is null) return;
        if (ReferenceEquals(history.StatePoint, _shown))
        {
            history.Undo();
            history.DiscardRedo();
        }
        _shown = null;
    }
}
