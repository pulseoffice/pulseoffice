using PulseOffice.Foundation.Languages;
using PulseOffice.Foundation.Text;

namespace PulseOffice.Sheets.Engine.Localization;

public interface IFunctionNameVocabulary
{
    IReadOnlyList<string> SupportedLanguages { get; }

    string ToCanonical(string name, string language);

    string ToLanguage(string canonicalName, string language);

    IEnumerable<string> NamesIn(string language);
}

public sealed class FunctionNameVocabulary : IFunctionNameVocabulary
{
    private const string EnglishTag = "en";

    private static readonly Lazy<LanguageResources<Names>> Shared = new(() => Resources(LanguageTable.Shared));

    private readonly LanguageResources<Names> _names;

    public FunctionNameVocabulary() : this(Shared.Value)
    {
    }

    public FunctionNameVocabulary(ILanguageTable languages) : this(Resources(languages))
    {
    }

    private FunctionNameVocabulary(LanguageResources<Names> names)
    {
        _names = names;
        SupportedLanguages = [EnglishTag, .. names.Tags.Where(tag => tag != EnglishTag).Order(StringComparer.Ordinal)];
    }

    private sealed record Names(IReadOnlyDictionary<string, string> Local, WordTable<string> Canonical, WordTable<string> English);

    public IReadOnlyList<string> SupportedLanguages { get; }

    public string ToCanonical(string name, string language)
    {
        ArgumentNullException.ThrowIfNull(name);
        var names = For(language);
        if (names.Canonical.TryGetExact(name, out var canonical)) return canonical;
        if (names.English.Contains(name)) return name;
        return names.Canonical.TryGetAlike(name, out canonical) || names.English.TryGetAlike(name, out canonical) ? canonical : name;
    }

    public string ToLanguage(string canonicalName, string language)
    {
        ArgumentNullException.ThrowIfNull(canonicalName);
        return For(language).Local.GetValueOrDefault(canonicalName, canonicalName);
    }

    public IEnumerable<string> NamesIn(string language) => For(language).Local.Values;

    private Names For(string language) => _names.For(language) ?? _names.For(EnglishTag)!;

    private static LanguageResources<Names> Resources(ILanguageTable languages) =>
        new(typeof(FunctionNameVocabulary).Assembly, "PulseOffice.Sheets.Engine.FunctionNames.", ".txt", Read, languages);

    private static Names Read(Stream stream, string tag)
    {
        var entries = new KeyedLines().Read(stream).ToList();
        var match = new WordMatching().For(tag);
        return new Names(
            entries.ToDictionary(StringComparer.OrdinalIgnoreCase),
            new WordTable<string>(entries.Select(entry => KeyValuePair.Create(entry.Value, entry.Key)), match),
            new WordTable<string>(entries.Select(entry => KeyValuePair.Create(entry.Key, entry.Key)), match));
    }
}
