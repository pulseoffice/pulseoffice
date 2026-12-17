using PulseOffice.Document.Commands;

namespace PulseOffice.UI.Controls.Panels;

public interface ILivePreviewPanels
{
    Task<T?> EditAsync<T>(UndoStack history, string key, string description, ILivePreviewContent view, Action<T> preview,
        CancellationToken ct, string? returnTo = null) where T : class;
}

public interface ILivePreviewModals
{
    Task<T?> EditAsync<T>(UndoStack history, string titleKey, string description, ILivePreviewContent view, Action<T> preview,
        CancellationToken ct) where T : class;
}

public sealed class LivePreviewPanels(ISidePanelDialogs panels) : ILivePreviewPanels
{
    public Task<T?> EditAsync<T>(UndoStack history, string key, string description, ILivePreviewContent view, Action<T> preview,
        CancellationToken ct, string? returnTo = null) where T : class =>
        new LivePreviewRun<T>(history, description, view, preview).RunAsync(() => panels.ShowAsync<T>(key, view, ct, returnTo));
}

public sealed class LivePreviewModals(IFlowModals modals) : ILivePreviewModals
{
    public Task<T?> EditAsync<T>(UndoStack history, string titleKey, string description, ILivePreviewContent view, Action<T> preview,
        CancellationToken ct) where T : class =>
        new LivePreviewRun<T>(history, description, view, preview).RunAsync(() => modals.ShowAsync<T>(view, titleKey, ct));
}

public sealed class LivePreviewRun<T>(UndoStack history, string description, ILivePreviewContent view, Action<T> preview) where T : class
{
    public async Task<T?> RunAsync(Func<Task<T?>> show)
    {
        ArgumentNullException.ThrowIfNull(history);
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(preview);
        ArgumentNullException.ThrowIfNull(show);
        var session = new LivePreviewSession(history, description);
        void OnChanged(object? sender, EventArgs e)
        {
            if (view.PreviewResult() is T value) session.Show(() => preview(value));
        }
        view.PreviewChanged += OnChanged;
        try
        {
            return await show().ConfigureAwait(true);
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
