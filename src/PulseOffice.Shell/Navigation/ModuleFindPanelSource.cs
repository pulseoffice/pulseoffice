using Avalonia.Threading;
using PulseOffice.Foundation.Modules;
using PulseOffice.UI.Controls.Search;

namespace PulseOffice.Shell.Navigation;

public sealed class ModuleFindPanelSource : IFindPanelSource
{
    private readonly IDocumentWorkspace _workspace;
    private readonly Dictionary<ModuleKind, Func<IFindPanelSource>> _factories = [];
    private readonly Dictionary<ModuleKind, IFindPanelSource> _sources = [];
    private IFindPanelSource? _highlighting;

    public ModuleFindPanelSource(IDocumentWorkspace workspace)
    {
        _workspace = workspace ?? throw new ArgumentNullException(nameof(workspace));
        workspace.ActiveChanged += (_, _) => Dispatcher.UIThread.Post(() => Changed?.Invoke(this, EventArgs.Empty), DispatcherPriority.Background);
    }

    public event EventHandler? Changed;

    public void Register(ModuleKind module, Func<IFindPanelSource> source) => _factories[module] = source;

    public IFindReplaceTarget? Target() => Active?.Target();

    public void Highlight(FindRequest request)
    {
        var active = Active;
        if (!ReferenceEquals(active, _highlighting)) _highlighting?.ClearHighlights();
        _highlighting = active;
        active?.Highlight(request);
    }

    public void ClearHighlights()
    {
        _highlighting?.ClearHighlights();
        _highlighting = null;
    }

    public Task OpenReplaceAsync(string query) => Active?.OpenReplaceAsync(query) ?? Task.CompletedTask;

    private IFindPanelSource? Active
    {
        get
        {
            if (_workspace.Active is not { } document) return null;
            if (_sources.TryGetValue(document.Module, out var known)) return known;
            return _factories.TryGetValue(document.Module, out var factory) ? _sources[document.Module] = factory() : null;
        }
    }
}
