using PulseOffice.Localization;

namespace PulseOffice.Shell;

public sealed class EmbeddedDocumentOpener(Func<IDocumentOpenRouter> router, Func<IDocumentWorkspace> workspace, ITextCatalog texts) : PulseOffice.UI.Controls.Objects.IInAppFileOpener
{
    private static readonly IReadOnlySet<string> NativeExtensions =
        new HashSet<string>([".odt", ".ods", ".odp", ".docx", ".xlsx", ".pptx"], StringComparer.OrdinalIgnoreCase);

    public bool CanOpen(string path) => NativeExtensions.Contains(Path.GetExtension(path)) && router().CanOpen(path);

    public Task OpenAsync(string path, CancellationToken ct = default) => OpenAsync(path, bound: false, ct);

    public Task OpenBoundAsync(string path, CancellationToken ct = default) => OpenAsync(path, bound: true, ct);

    private async Task OpenAsync(string path, bool bound, CancellationToken ct)
    {
        var host = workspace().Active;
        await router().OpenAsync(path, ct).ConfigureAwait(true);
        if (host is null || workspace().Documents.FirstOrDefault(document => !ReferenceEquals(document, host) && string.Equals(document.Path, path, StringComparison.Ordinal)) is not { } opened) return;
        if (bound) opened.BindToHost(host, texts.Format("embedded.boundTitle", Path.GetFileNameWithoutExtension(path), host.Title));
        else opened.ReturnsTo = host;
    }
}
