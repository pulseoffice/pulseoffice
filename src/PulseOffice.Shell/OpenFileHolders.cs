using PulseOffice.Platform;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Shell;

public sealed class OpenFileHolders(IDocumentWorkspace workspace, IHostSystem host) : IOpenFileHolders
{
    private readonly CanonicalPaths _canonical = new();

    public string? HolderOf(string path, string? ownPath)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        var target = _canonical.Of(path);
        if (ownPath is { Length: > 0 } && Same(ownPath, target)) return null;
        return workspace.Documents.FirstOrDefault(document => document.Path is { Length: > 0 } open && Same(open, target))?.DisplayName;
    }

    private bool Same(string path, string canonical) => string.Equals(_canonical.Of(path), canonical, host.PathComparison);
}
