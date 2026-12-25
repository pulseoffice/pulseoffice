namespace PulseOffice.UI.Icons;

public sealed class CompositeIconCatalog : IIconCatalog
{
    private readonly IReadOnlyList<IIconCatalog> _catalogs;
    private readonly Dictionary<string, IconGeometry> _mirrored;

    public CompositeIconCatalog(IEnumerable<IIconCatalog> catalogs)
    {
        _catalogs = [.. catalogs];
        _mirrored = MirroredIcons.Keys.Where(key => Drawn(key) is not null).ToDictionary(key => key, key => Drawn(key)! with { Mirrors = true }, StringComparer.Ordinal);
    }

    public IconGeometry? Find(string key) => _mirrored.GetValueOrDefault(key) ?? Drawn(key);

    private IconGeometry? Drawn(string key)
    {
        foreach (var catalog in _catalogs)
            if (catalog.Find(key) is { } geometry) return geometry;

        return null;
    }

    public bool Contains(string key) => Find(key) is not null;

    public IReadOnlyCollection<string> Keys => [.. _catalogs.SelectMany(catalog => catalog.Keys).Distinct()];
}
