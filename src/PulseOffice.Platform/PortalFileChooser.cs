namespace PulseOffice.Platform;

public sealed record PortalFilter(string Name, IReadOnlyList<string> Patterns);

public sealed record PortalOpenRequest(string ParentWindow, string Title, IReadOnlyList<PortalFilter> Filters, bool Multiple)
{
    public string? ReadOnlyChoiceLabel { get; init; }
}

public sealed record PortalOpenResult(IReadOnlyList<string> Paths, bool ReadOnly)
{
    public string? FilterName { get; init; }
}

public interface IPortalFileChooser
{
    bool IsAvailable { get; }

    Task<PortalOpenResult?> OpenFileAsync(PortalOpenRequest request, CancellationToken ct = default);
}

public sealed class NoPortalFileChooser : IPortalFileChooser
{
    public bool IsAvailable => false;

    public Task<PortalOpenResult?> OpenFileAsync(PortalOpenRequest request, CancellationToken ct = default) => Task.FromResult<PortalOpenResult?>(null);
}

public sealed class PortalRequestNaming
{
    private readonly DocumentNamePatterns _patterns = new();

    public const string ReadOnlyChoice = "pulseoffice-read-only";

    public string Token(Guid id) => "pulseoffice" + id.ToString("N");

    public string RequestPath(string uniqueName, string token)
    {
        ArgumentException.ThrowIfNullOrEmpty(uniqueName);
        var sender = uniqueName.TrimStart(':').Replace('.', '_');
        return $"/org/freedesktop/portal/desktop/request/{sender}/{token}";
    }

    public IReadOnlyList<string> Patterns(FileFilter filter)
    {
        ArgumentNullException.ThrowIfNull(filter);
        return [.. filter.Extensions.SelectMany(_patterns.WithoutOwnerFiles)];
    }

    public PortalOpenResult? Answer(uint response, IReadOnlyList<string> uris, bool? writable) =>
        Answer(response, uris, writable, new Dictionary<string, string>(), null);

    public PortalOpenResult? Answer(uint response, IReadOnlyList<string> uris, bool? writable, IReadOnlyDictionary<string, string> choices, string? filterName)
    {
        ArgumentNullException.ThrowIfNull(uris);
        ArgumentNullException.ThrowIfNull(choices);
        if (response != 0) return null;
        var paths = uris.Select(uri => Uri.TryCreate(uri, UriKind.Absolute, out var parsed) && parsed.IsFile ? parsed.LocalPath : null)
            .OfType<string>().ToList();
        var chosenReadOnly = choices.TryGetValue(ReadOnlyChoice, out var chosen) && string.Equals(chosen, "true", StringComparison.OrdinalIgnoreCase);
        return paths.Count == 0 ? null : new PortalOpenResult(paths, chosenReadOnly || writable == false) { FilterName = filterName };
    }
}
