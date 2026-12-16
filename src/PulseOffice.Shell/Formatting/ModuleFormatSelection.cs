using PulseOffice.Foundation.Modules;
using PulseOffice.UI.Controls.Formatting;

namespace PulseOffice.Shell.Formatting;

public interface IModuleFormatSources
{
    void Register(ModuleKind module, IFormatTargetSource source);
}

public sealed class ModuleFormatSelection : IFormatSelection, IModuleFormatSources
{
    private readonly IDocumentWorkspace _workspace;
    private readonly Dictionary<ModuleKind, IFormatTargetSource> _sources = [];
    private PulseOffice.Document.Commands.UndoStack? _history;

    public ModuleFormatSelection(IDocumentWorkspace workspace)
    {
        _workspace = workspace;
        workspace.ActiveChanged += (_, _) => Refollow();
        workspace.DocumentClosed += (_, _) => Refollow();
        workspace.ContextChanged += (_, _) => Raise();
    }

    public event EventHandler? Changed;

    public void Register(ModuleKind module, IFormatTargetSource source)
    {
        _sources[module] = source;
        if (source is IObservableFormatTargetSource observable)
            observable.Changed += (_, _) =>
            {
                if (_workspace.Active?.Module == module && ReferenceEquals(_sources.GetValueOrDefault(module), source)) Raise();
            };
    }

    public IFormatTarget? Current =>
        _workspace.Active is { IsLoading: false } document && _sources.TryGetValue(document.Module, out var source) ? source.Current : null;

    public bool ReadOnly => _workspace.Active?.IsReadOnly != false;

    private void Refollow()
    {
        if (_history is not null)
        {
            _history.Changed -= OnEdited;
            _history.ChangedOutsideHistory -= OnEdited;
        }
        _history = _workspace.Active?.History;
        if (_history is not null)
        {
            _history.Changed += OnEdited;
            _history.ChangedOutsideHistory += OnEdited;
        }
        Raise();
    }

    private void OnEdited(object? sender, EventArgs args) => Raise();

    private void Raise() => Changed?.Invoke(this, EventArgs.Empty);
}
