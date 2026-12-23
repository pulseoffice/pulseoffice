using System.Collections;
using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using Avalonia.Media;
using Avalonia.Media.Fonts;
using PulseOffice.Document.Fonts;
using PulseOffice.Typography.Sources;

namespace PulseOffice.UI.Controls.Fonts;

public sealed class FontFamilyMappingTable(IFontFaceOrder? order = null) : IReadOnlyDictionary<string, FontFamily>
{
    private readonly ConcurrentDictionary<string, FontFamily> _embedded = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, FontFamily> _substituted = new(StringComparer.OrdinalIgnoreCase);

    public FontFamily this[string key] => Find(key) ?? throw new KeyNotFoundException(key);

    public IEnumerable<string> Keys => this.Select(pair => pair.Key);

    public IEnumerable<FontFamily> Values => this.Select(pair => pair.Value);

    public int Count => this.Count();

    public bool ContainsKey(string key) => Find(key) is not null;

    public bool TryGetValue(string key, [MaybeNullWhen(false)] out FontFamily value)
    {
        order?.Settle(key);
        value = Find(key);
        return value is not null;
    }

    public IEnumerator<KeyValuePair<string, FontFamily>> GetEnumerator() =>
        _embedded.Concat(_substituted.Where(pair => !_embedded.ContainsKey(pair.Key))).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    internal FontFamily? Find(string family) =>
        _embedded.TryGetValue(family, out var target) || _substituted.TryGetValue(family, out target) ? target : null;

    internal bool Embeds(string family) => _embedded.ContainsKey(family);

    internal void Map(string family, FontFamily target) => _embedded[family] = target;

    public void Bundle(string family, FontFamily target) => Map(family, target);

    internal void Substitute(string family, FontFamily target) => _substituted[family] = target;
}

public interface IRuntimeFonts
{
    bool Contains(string family);

    int Register(IEnumerable<EmbeddedFontFile> files);

    FontFamily Resolve(string? family);
}

public sealed class RuntimeFonts(FontFamilyMappingTable mappings) : IRuntimeFonts
{
    private const string CollectionKey = "fonts:PulseOffice";

    private RuntimeFontCollection? _collection;
    private readonly HashSet<string> _faces = new(StringComparer.OrdinalIgnoreCase);
    private readonly Lock _lock = new();

    public bool Contains(string family) => mappings.Embeds(family);

    public int Register(IEnumerable<EmbeddedFontFile> files)
    {
        ArgumentNullException.ThrowIfNull(files);
        var added = 0;

        lock (_lock)
        {
            if (_collection is null)
            {
                _collection = new RuntimeFontCollection(new Uri(CollectionKey));
                FontManager.Current.AddFontCollection(_collection);
            }

            foreach (var file in files)
            {
                var key = $"{file.Family}|{file.Weight}|{file.Italic}";
                if (_faces.Contains(key) || Load(_collection, file) is not { } typeface) continue;
                _faces.Add(key);

                var target = new FontFamily($"{CollectionKey}#{typeface.FamilyName}");
                mappings.Map(file.Family, target);
                if (!string.Equals(typeface.FamilyName, file.Family, StringComparison.OrdinalIgnoreCase))
                    mappings.Map(typeface.FamilyName, target);
                added++;
            }
        }

        return added;
    }

    private static GlyphTypeface? Load(RuntimeFontCollection collection, EmbeddedFontFile file)
    {
        try
        {
            using var stream = new MemoryStream(file.Data, writable: false);
            return collection.TryAddGlyphTypeface(stream, out var typeface) ? typeface : null;
        }
        catch (Exception ex) when (ex is InvalidDataException or ArgumentException or InvalidOperationException
            or IndexOutOfRangeException or EndOfStreamException or NotSupportedException)
        {
            return null;
        }
    }

    public FontFamily Resolve(string? family)
    {
        if (string.IsNullOrWhiteSpace(family)) return FontFamily.Default;
        return mappings.Find(family) ?? new FontFamily(family);
    }

    private sealed class RuntimeFontCollection(Uri key) : FontCollectionBase
    {
        public override Uri Key { get; } = key;
    }
}

public sealed class AvaloniaInstalledFontNames : IInstalledFontNames
{
    public IReadOnlyList<string> Families
    {
        get
        {
            try
            {
                return [.. FontManager.Current.SystemFonts.Select(family => family.Name).Where(name => !name.StartsWith('.'))];
            }
            catch (InvalidOperationException)
            {
                return [];
            }
        }
    }
}
