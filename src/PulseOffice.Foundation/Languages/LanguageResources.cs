using System.Collections.Concurrent;
using System.Reflection;

namespace PulseOffice.Foundation.Languages;

public interface ILanguageResources<out T> where T : class
{
    IReadOnlyCollection<string> Tags { get; }

    T? For(string? tag);
}

public sealed class LanguageResources<T>(Assembly assembly, string prefix, string suffix, Func<Stream, string, T> read, ILanguageTable languages) : ILanguageResources<T>
    where T : class
{
    public LanguageResources(Assembly assembly, string prefix, string suffix, Func<Stream, T> read, ILanguageTable languages)
        : this(assembly, prefix, suffix, (stream, _) => read(stream), languages)
    {
    }

    private readonly ConcurrentDictionary<string, T> _loaded = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, string> _chosen = new(StringComparer.OrdinalIgnoreCase);

    private readonly HashSet<string> _tags = new(
        assembly.GetManifestResourceNames()
            .Where(name => name.StartsWith(prefix, StringComparison.Ordinal) && name.EndsWith(suffix, StringComparison.Ordinal))
            .Select(name => name[prefix.Length..^suffix.Length]),
        StringComparer.OrdinalIgnoreCase);

    public IReadOnlyCollection<string> Tags => _tags;

    public T? For(string? tag)
    {
        if (string.IsNullOrWhiteSpace(tag)) return null;
        var chosen = _chosen.GetOrAdd(tag, Choose);
        return chosen.Length == 0 ? null : _loaded.GetOrAdd(chosen, Read);
    }

    private string Choose(string tag)
    {
        if (languages.Nearest(tag) is { } definition) return Longest(tag, definition.Script) ?? Longest(definition.Tag, definition.Script) ?? string.Empty;
        return Longest(tag, null) ?? string.Empty;
    }

    private string? Longest(string tag, string? script)
    {
        for (var shorter = tag.Replace('_', '-'); shorter.Length > 0; shorter = shorter.LastIndexOf('-') is > 0 and var dash ? shorter[..dash] : string.Empty)
        {
            if (_tags.TryGetValue(shorter, out var exact) && (script is null || languages.Nearest(exact) is not { } definition || definition.Script == script)) return exact;
        }
        return null;
    }

    private T Read(string tag)
    {
        using var stream = assembly.GetManifestResourceStream(prefix + tag + suffix)!;
        return read(stream, tag);
    }
}
