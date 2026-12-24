using System.Collections.Concurrent;
using System.Reflection;
using System.Resources;
using System.Text.Json;

namespace PulseOffice.Localization;

public interface ITextCatalog
{
    UiLanguage Language { get; }

    string this[string key] { get; }

    string Format(string key, params object?[] arguments);

    bool Contains(string key);

    string In(UiLanguage language, string key) => this[key];

    IReadOnlyCollection<string> KeysIn(UiLanguage language) => [];

    void Use(UiLanguage language);

    event EventHandler? LanguageChanged;
}

public interface ITextCatalogSource
{
    IReadOnlyDictionary<string, string> Read(UiLanguage language);
}

public sealed class TextCatalog : ITextCatalog
{
    private readonly ITextCatalogSource _source;
    private readonly ConcurrentDictionary<UiLanguage, IReadOnlyDictionary<string, string>> _loaded = new();
    private IReadOnlyDictionary<string, string> _current = new Dictionary<string, string>();
    private IReadOnlyDictionary<string, string> _fallback = new Dictionary<string, string>();

    public TextCatalog(UiLanguage language = UiLanguage.System) : this(new EmbeddedTextCatalogSource(), language)
    {
    }

    public TextCatalog(ITextCatalogSource source, UiLanguage language)
    {
        _source = source ?? throw new ArgumentNullException(nameof(source));
        Use(language);
    }

    public UiLanguage Language { get; private set; } = UiLanguage.English;

    public event EventHandler? LanguageChanged;

    public void Use(UiLanguage language)
    {
        var resolved = language.Resolve();

        Language = resolved;
        _current = Load(resolved);

        _fallback = resolved == UiLanguage.English ? _current : Load(UiLanguage.English);

        LanguageChanged?.Invoke(this, EventArgs.Empty);
    }

    public string this[string key]
    {
        get
        {
            ArgumentException.ThrowIfNullOrEmpty(key);

            if (_current.TryGetValue(key, out var text)) return text;
            if (_fallback.TryGetValue(key, out var english)) return english;

            return $"⟦{key}⟧";
        }
    }

    public string Format(string key, params object?[] arguments) =>
        string.Format(System.Globalization.CultureInfo.CurrentCulture, this[CountedKey(key, arguments)], arguments);

    private string CountedKey(string key, object?[] arguments)
    {
        var catalog = _current.ContainsKey(key) || !_fallback.ContainsKey(key) ? _current : _fallback;
        for (var index = 0; index < arguments.Length; index++)
        {
            var singular = key + ".one" + (index == 0 ? string.Empty : index.ToString(System.Globalization.CultureInfo.InvariantCulture));
            if (IsOne(arguments[index]) && catalog.ContainsKey(singular)) return singular;
        }
        return key;
    }

    private static bool IsOne(object? count) => count is 1 or 1L or (short)1 or (byte)1 or 1U or 1UL;

    public bool Contains(string key) =>
        _current.ContainsKey(key) || _fallback.ContainsKey(key);

    public string In(UiLanguage language, string key)
    {
        ArgumentException.ThrowIfNullOrEmpty(key);
        return Load(language.Resolve()).TryGetValue(key, out var text) ? text : this[key];
    }

    public IReadOnlyCollection<string> KeysIn(UiLanguage language) => Load(language).Keys.ToList();

    private IReadOnlyDictionary<string, string> Load(UiLanguage language) =>
        _loaded.GetOrAdd(language, _source.Read);
}

public sealed class EmbeddedTextCatalogSource : ITextCatalogSource
{
    public IReadOnlyDictionary<string, string> Read(UiLanguage language)
    {
        var assembly = typeof(TextCatalog).Assembly;
        var name = $"PulseOffice.Localization.Resources.{language.ToCode()}.json";

        using var stream = assembly.GetManifestResourceStream(name)
            ?? throw new MissingManifestResourceException(
                $"Missing text catalog for language '{language.ToCode()}'.");

        var parsed = JsonSerializer.Deserialize<Dictionary<string, string>>(stream)
            ?? throw new InvalidDataException($"Unreadable text catalog: {name}.");

        return parsed;
    }
}
