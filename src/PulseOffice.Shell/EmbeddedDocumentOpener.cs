namespace PulseOffice.Shell;

public sealed class EmbeddedDocumentOpener(Func<IDocumentOpenRouter> router) : PulseOffice.UI.Controls.Objects.IInAppFileOpener
{
    private static readonly IReadOnlySet<string> NativeExtensions =
        new HashSet<string>([".odt", ".ods", ".odp", ".docx", ".xlsx", ".pptx"], StringComparer.OrdinalIgnoreCase);

    public bool CanOpen(string path) => NativeExtensions.Contains(Path.GetExtension(path)) && router().CanOpen(path);

    public Task OpenAsync(string path, CancellationToken ct = default) => router().OpenAsync(path, ct);
}
