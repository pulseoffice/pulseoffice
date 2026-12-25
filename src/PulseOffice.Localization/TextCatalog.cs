using System.Collections.Concurrent;
using System.Globalization;
using PulseOffice.Foundation.Languages;
using PulseOffice.Localization.Languages;

namespace PulseOffice.Localization;

public interface ITextCatalog
{
    UiLanguage Language { get; }

    string this[string key] { get; }

    string Format(string key, params object?[] arguments);

    string FormatPlain(string key, params object?[] arguments) => Format(key, arguments);

    string Isolated(string text) => text;

    bool IsRightToLeft => false;

    bool Contains(string key);

    string In(UiLanguage language, string key) => this[key];

    IReadOnlyCollection<string> KeysIn(UiLanguage language) => [];

    void Use(UiLanguage language);

    event EventHandler? LanguageChanged;
}

public sealed class TextCatalog : ITextCatalog
{
    private const string FirstStrongIsolate = "\u2068";
    private const string PopIsolate = "\u2069";
    private const string LeftToRightMark = "\u200E";
    private const string RightToLeftMark = "\u200F";

    private readonly ITextCatalogSource _source;
    private readonly IInterfaceLanguages _languages;
    private readonly IPluralKeys _pluralKeys;
    private readonly ConcurrentDictionary<UiLanguage, Catalog> _loaded = new();
    private Catalog _current;

    public TextCatalog(UiLanguage language = default) : this(new EmbeddedTextCatalogSource(), language)
    {
    }

    public TextCatalog(ITextCatalogSource source, UiLanguage language) : this(source, new InterfaceLanguages(LanguageTable.Shared, source), new PluralKeys(), language)
    {
    }

    public TextCatalog(ITextCatalogSource source, IInterfaceLanguages languages, IPluralKeys pluralKeys, UiLanguage language)
    {
        _source = source ?? throw new ArgumentNullException(nameof(source));
        _languages = languages ?? throw new ArgumentNullException(nameof(languages));
        _pluralKeys = pluralKeys ?? throw new ArgumentNullException(nameof(pluralKeys));
        _current = Load(language);
    }

    private sealed record Catalog(UiLanguage Language, IReadOnlyDictionary<string, string> Texts, IPluralRule Plural, bool IsRightToLeft);

    public UiLanguage Language => _current.Language;

    public bool IsRightToLeft => _current.IsRightToLeft;

    public event EventHandler? LanguageChanged;

    public void Use(UiLanguage language)
    {
        _current = Load(language);
        LanguageChanged?.Invoke(this, EventArgs.Empty);
    }

    public string this[string key]
    {
        get
        {
            ArgumentException.ThrowIfNullOrEmpty(key);
            return Holding(key)?.Texts[key] ?? $"⟦{key}⟧";
        }
    }

    public string Format(string key, params object?[] arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        return FormatPlain(key, _current.IsRightToLeft ? [.. arguments.Select(argument => argument is string text ? Isolated(text) : argument)] : arguments);
    }

    public string Isolated(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (!_current.IsRightToLeft || text.Length == 0) return text;
        var edge = FirstStrongLetter.IsRightToLeft(text) ? RightToLeftMark : LeftToRightMark;
        return FirstStrongIsolate + edge + text + edge + PopIsolate;
    }

    public string FormatPlain(string key, params object?[] arguments)
    {
        ArgumentException.ThrowIfNullOrEmpty(key);
        ArgumentNullException.ThrowIfNull(arguments);
        var text = Holding(key) is { } catalog ? Counted(catalog, key, arguments) : this[key];
        return string.Format(CultureInfo.CurrentCulture, text, arguments);
    }

    private string Counted(Catalog catalog, string key, object?[] arguments)
    {
        for (var index = 0; index < arguments.Length; index++)
        {
            var form = catalog.Plural.FormOf(arguments[index]);
            if (form == PluralForm.Other) continue;
            if (catalog.Texts.TryGetValue(_pluralKeys.KeyOf(key, form, index), out var text) && Says(text, form, arguments[index], index)) return text;
        }
        return catalog.Texts[key];
    }

    private static bool Says(string text, PluralForm form, object? count, int index) =>
        text.Contains("{" + index.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal) || Convert.ToDecimal(count, CultureInfo.InvariantCulture) == Named(form);

    private static decimal? Named(PluralForm form) => form switch
    {
        PluralForm.Zero => 0,
        PluralForm.One => 1,
        PluralForm.Two => 2,
        _ => null,
    };

    public bool Contains(string key) => Holding(key) is not null;

    public string In(UiLanguage language, string key)
    {
        ArgumentException.ThrowIfNullOrEmpty(key);
        return Load(language).Texts.TryGetValue(key, out var text) ? text : this[key];
    }

    public IReadOnlyCollection<string> KeysIn(UiLanguage language) => Load(language).Texts.Keys.ToList();

    private Catalog? Holding(string key)
    {
        if (_current.Texts.ContainsKey(key)) return _current;
        var english = _current.Language == UiLanguage.English ? _current : Load(UiLanguage.English);
        return english.Texts.ContainsKey(key) ? english : null;
    }

    private Catalog Load(UiLanguage language)
    {
        var definition = _languages.Definition(language);
        return _loaded.GetOrAdd(UiLanguage.Of(definition.Tag), chosen => new Catalog(chosen, _source.Read(chosen), definition.Plural, definition.IsRightToLeft));
    }
}
