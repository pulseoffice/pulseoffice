namespace PulseOffice.Shell;

public interface IDocumentWindowPlacement
{
    void Place(IReadOnlyList<IReadOnlyList<string>> windows);
}

public sealed class DocumentWindowPlacement(Func<IShellWindowHost> host) : IDocumentWindowPlacement
{
    public void Place(IReadOnlyList<IReadOnlyList<string>> windows)
    {
        ArgumentNullException.ThrowIfNull(windows);
        var windowHost = host();
        var open = windowHost.Windows.SelectMany(window => window.Workspace.Documents)
            .Where(document => !document.IsLoading && document.Path is { Length: > 0 })
            .GroupBy(document => document.Path!, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
        var groups = windows.Skip(1)
            .Select(window => window.Select(path => open.GetValueOrDefault(path)).OfType<OpenDocument>().ToList())
            .Where(documents => documents.Count > 0)
            .ToList();
        foreach (var documents in groups)
        {
            if (windowHost.TearOff(documents[0], null) is not { } target) continue;
            foreach (var document in documents.Skip(1)) windowHost.MoveTo(document, target, -1);
        }
    }
}
