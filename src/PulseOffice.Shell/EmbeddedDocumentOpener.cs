namespace PulseOffice.Shell;

public sealed class EmbeddedDocumentOpener(Func<IDocumentOpenRouter> router, Func<IDocumentWorkspace> workspace) : PulseOffice.UI.Controls.Objects.IInAppFileOpener
{
    private static readonly IReadOnlySet<string> NativeExtensions =
        new HashSet<string>([".odt", ".ods", ".odp", ".docx", ".xlsx", ".pptx"], StringComparer.OrdinalIgnoreCase);

    public bool CanOpen(string path) => NativeExtensions.Contains(Path.GetExtension(path)) && router().CanOpen(path);

    public async Task OpenAsync(string path, CancellationToken ct = default)
    {
        var host = workspace().Active;
        await router().OpenAsync(path, ct).ConfigureAwait(true);
        if (host is not null && workspace().Documents.FirstOrDefault(document => !ReferenceEquals(document, host) && string.Equals(document.Path, path, StringComparison.Ordinal)) is { } opened)
            opened.ReturnsTo = host;
    }
}
