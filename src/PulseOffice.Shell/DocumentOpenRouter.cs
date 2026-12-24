using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using PulseOffice.Platform;

namespace PulseOffice.Shell;

public interface IWorkspaceOpener
{
    ModuleKind Module { get; }

    IReadOnlyList<FileFilter> ReadableFilters { get; }

    bool Handles(string path);

    Task OpenAsync(string path, CancellationToken ct = default);

    Task<bool> OpenAsNewAsync(string path, CancellationToken ct = default);
}

public interface IDocumentModuleOf
{
    ModuleKind? ModuleOf(string path);
}

public interface IDocumentOpenRouter
{
    bool CanOpen(string path);

    Task OpenAsync(string path, CancellationToken ct = default);

    Task OpenDialogAsync(CancellationToken ct = default);

    Task<bool> OpenAsNewAsync(string path, CancellationToken ct = default);

    Task EditAsync(string path, CancellationToken ct = default);

    OpenDocument? FindOpen(string path);
}

public sealed class DocumentOpenRouter(
    IEnumerable<IWorkspaceOpener> openers,
    IFileDialogService dialogs,
    ITextCatalog texts,
    IDocumentWorkspace workspace,
    ITemplateLibrary templates,
    IHostSystem host) : IDocumentOpenRouter, IDocumentModuleOf
{
    private readonly IReadOnlyList<IWorkspaceOpener> _openers = [.. openers];

    private readonly List<string> _opening = [];

    private readonly CanonicalPaths _canonical = new();

    public ModuleKind? ModuleOf(string path) =>
        string.IsNullOrEmpty(path) ? null : _openers.FirstOrDefault(o => o.Handles(path))?.Module;

    public bool CanOpen(string path) => !string.IsNullOrEmpty(path) && _openers.Any(o => o.Handles(path));

    public async Task<bool> OpenAsNewAsync(string path, CancellationToken ct = default) =>
        !string.IsNullOrEmpty(path) && _openers.FirstOrDefault(o => o.Handles(path)) is { } opener
        && await opener.OpenAsNewAsync(path, ct).ConfigureAwait(true);

    public async Task OpenAsync(string path, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        await RouteAsync(path, ct).ConfigureAwait(true);
    }

    public Task EditAsync(string path, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        return EditWithAsync(_openers.FirstOrDefault(o => o.Handles(path)), path, ct);
    }

    private async Task EditWithAsync(IWorkspaceOpener? opener, string path, CancellationToken ct)
    {
        if (AlreadyOpen(path)) return;
        if (opener is null) return;

        var full = _canonical.Of(path);
        if (_opening.Any(pending => string.Equals(pending, full, PathComparison)))
        {
            if (workspace.Documents.FirstOrDefault(document => document is { IsLoading: true, LoadingPath: { } loading }
                    && string.Equals(_canonical.Of(loading), full, PathComparison)) is { } placeholder)
                workspace.Activate(placeholder);
            return;
        }
        _opening.Add(full);
        try
        {
            await opener.OpenAsync(path, ct).ConfigureAwait(true);
        }
        finally
        {
            _opening.Remove(full);
        }
    }

    private async Task RouteAsync(string path, CancellationToken ct, IWorkspaceOpener? chosen = null)
    {
        if (templates.IsTemplate(path))
        {
            if (chosen is not null && chosen.Handles(path)) await chosen.OpenAsNewAsync(path, ct).ConfigureAwait(true);
            else await OpenAsNewAsync(path, ct).ConfigureAwait(true);
            return;
        }

        await EditWithAsync(chosen is not null && chosen.Handles(path) ? chosen : _openers.FirstOrDefault(o => o.Handles(path)), path, ct).ConfigureAwait(true);
    }

    public async Task OpenDialogAsync(CancellationToken ct = default)
    {
        var (filters, owners) = DialogFilters();

        var file = await dialogs.OpenDocumentAsync(texts["dialog.open.title"], filters, ct).ConfigureAwait(true);
        if (file is null) return;

        var path = file.Path;
        var alreadyOpen = FindOpen(path) is not null;
        var chosen = file.Filter is { } filter ? owners.FirstOrDefault(owner => ReferenceEquals(owner.Filter, filter)).Opener : null;

        await using (file.ConfigureAwait(true))
            await RouteAsync(path, ct, chosen).ConfigureAwait(true);
        if (file.ReadOnlyRequested && !alreadyOpen && FindOpen(path) is { } opened) opened.IsReadOnly = true;
    }

    private (List<FileFilter> Filters, List<(FileFilter Filter, IWorkspaceOpener Opener)> Owners) DialogFilters()
    {
        var current = workspace.Active?.Module;
        var ordered = _openers.OrderBy(opener => opener.Module == current ? 0 : 1).ThenBy(opener => DialogRank(opener.Module)).ToList();
        var owners = ordered.SelectMany(opener => opener.ReadableFilters.Select(filter => (Filter: filter, Opener: opener))).ToList();
        var moduleFilters = owners.Select(owner => owner.Filter).ToList();
        var allExtensions = moduleFilters.SelectMany(f => f.Extensions).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (allExtensions.Count == 0) return (moduleFilters, owners);
        var all = new FileFilter(texts["dialog.open.allSupported"], allExtensions);
        return ([all, .. moduleFilters], owners);
    }

    private static int DialogRank(ModuleKind module) => module switch
    {
        ModuleKind.Documents => 0,
        ModuleKind.Sheets => 1,
        _ => 2,
    };

    private StringComparison PathComparison => host.PathComparison;

    public OpenDocument? FindOpen(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        var full = _canonical.Of(path);
        return workspace.Documents.FirstOrDefault(document => document.Path is { } open && string.Equals(_canonical.Of(open), full, PathComparison));
    }

    private bool AlreadyOpen(string path)
    {
        if (FindOpen(path) is not { } existing)
            return false;
        workspace.Activate(existing);
        return true;
    }
}
