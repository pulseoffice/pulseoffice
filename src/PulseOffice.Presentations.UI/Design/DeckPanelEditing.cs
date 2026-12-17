using PulseOffice.UI.Controls.Panels;

namespace PulseOffice.Presentations.UI.Design;

public interface IDeckPanelEditing
{
    Task<T?> EditAsync<T>(DeckTarget target, string key, string description, ILivePreviewContent view, Action<T> preview, CancellationToken ct,
        string? returnTo = null) where T : class;

    Task<T?> EditInModalAsync<T>(DeckTarget target, string titleKey, string description, ILivePreviewContent view, Action<T> preview,
        CancellationToken ct) where T : class;
}

public sealed class DeckPanelEditing(ILivePreviewPanels panels, ILivePreviewModals modals) : IDeckPanelEditing
{
    public Task<T?> EditAsync<T>(DeckTarget target, string key, string description, ILivePreviewContent view, Action<T> preview, CancellationToken ct,
        string? returnTo = null) where T : class
    {
        ArgumentNullException.ThrowIfNull(target);
        return panels.EditAsync(target.Actions.History, key, description, view, preview, ct, returnTo);
    }

    public Task<T?> EditInModalAsync<T>(DeckTarget target, string titleKey, string description, ILivePreviewContent view, Action<T> preview,
        CancellationToken ct) where T : class
    {
        ArgumentNullException.ThrowIfNull(target);
        return modals.EditAsync(target.Actions.History, titleKey, description, view, preview, ct);
    }
}
