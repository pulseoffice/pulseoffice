using System.Globalization;
using System.Text.Json;
using PulseOffice.Foundation.Languages;
using PulseOffice.Foundation.Text;
using PulseOffice.Sheets.Values;

namespace PulseOffice.Sheets.Formatting;

public sealed record DateLetters(char Day, char Month, char Year, char Hour, char Minute, char Second);

public sealed record SpreadsheetWords(
    string True,
    string False,
    string General,
    IReadOnlyDictionary<CellError, string> Errors,
    IReadOnlyDictionary<string, string> Colors,
    IReadOnlyDictionary<string, string> ColorAliases,
    DateLetters DateLetters,
    string DayMonth,
    string DayMonthYear,
    IWordMatch Match)
{
    private const string EnglishGeneral = "General";
    private const string StandardGeneral = "Standard";

    private IReadOnlyList<string> GeneralWords => field ??= [.. new[] { General, EnglishGeneral, StandardGeneral }.Distinct(StringComparer.OrdinalIgnoreCase).OrderByDescending(word => word.Length)];

    public bool IsGeneral(string text) => GeneralWords.Contains(text, Match);

    public int GeneralLengthAt(string code, int index)
    {
        foreach (var word in GeneralWords)
            if (Match.StartsAt(code, index, word)) return word.Length;
        return 0;
    }

    public bool Logical(string text, out bool value)
    {
        value = Match.Equals(text, True);
        return value || Match.Equals(text, False);
    }
}

public interface ISpreadsheetVocabulary
{
    IReadOnlyList<string> Languages { get; }

    SpreadsheetWords English { get; }

    SpreadsheetWords For(string? language);

    string? CanonicalColor(string name);
}

public sealed class SpreadsheetVocabulary : ISpreadsheetVocabulary
{
    private const string EnglishTag = "en";
    private const string DefaultDayMonth = "dd-mmm";
    private const string DefaultDayMonthYear = "dd-mmm-yyyy";

    private static readonly Lazy<SpreadsheetVocabulary> Loaded = new(() => new SpreadsheetVocabulary(LanguageTable.Shared));

    private readonly LanguageResources<SpreadsheetWords> _words;
    private readonly Lazy<SpreadsheetWords> _english;
    private readonly Lazy<SpreadsheetWords> _unknown;
    private readonly Lazy<Dictionary<string, string>> _colors;

    public SpreadsheetVocabulary(ILanguageTable languages)
    {
        ArgumentNullException.ThrowIfNull(languages);
        _english = new Lazy<SpreadsheetWords>(ReadEnglish);
        _unknown = new Lazy<SpreadsheetWords>(() => English with { DayMonth = DefaultDayMonth, DayMonthYear = DefaultDayMonthYear });
        _words = new LanguageResources<SpreadsheetWords>(typeof(SpreadsheetVocabulary).Assembly, "PulseOffice.Sheets.Vocabulary.", ".json", (stream, tag) => Read(stream, English, tag), languages);
        _colors = new Lazy<Dictionary<string, string>>(AllColors);
        Languages = [EnglishTag, .. _words.Tags.Where(tag => tag != EnglishTag).Order(StringComparer.Ordinal)];
    }

    public static ISpreadsheetVocabulary Shared => Loaded.Value;

    public IReadOnlyList<string> Languages { get; }

    public SpreadsheetWords English => _english.Value;

    public SpreadsheetWords For(string? language) => _words.For(language) ?? _unknown.Value;

    public string? CanonicalColor(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        var trimmed = name.Trim();
        return English.Colors.ContainsKey(trimmed) ? trimmed.ToUpperInvariant() : trimmed.Any(char.IsLetter) ? _colors.Value.GetValueOrDefault(trimmed) : null;
    }

    private Dictionary<string, string> AllColors()
    {
        var all = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var words in Languages.Select(For))
        {
            foreach (var (canonical, local) in words.Colors) all.TryAdd(local, canonical);
            foreach (var (local, canonical) in words.ColorAliases) all.TryAdd(local, canonical);
        }
        return all;
    }

    private static SpreadsheetWords ReadEnglish()
    {
        using var stream = typeof(SpreadsheetVocabulary).Assembly.GetManifestResourceStream("PulseOffice.Sheets.Vocabulary.en.json")!;
        return Read(stream, null, EnglishTag);
    }

    private static SpreadsheetWords Read(Stream stream, SpreadsheetWords? english, string tag)
    {
        using var document = JsonDocument.Parse(stream);
        var root = document.RootElement;
        string Text(string name, string? fallback) => root.TryGetProperty(name, out var value) ? value.GetString()! : fallback!;

        var errors = new Dictionary<CellError, string>(english?.Errors ?? new Dictionary<CellError, string>());
        foreach (var (name, text) in Entries(root, "errors")) errors[Enum.Parse<CellError>(name, ignoreCase: true)] = text;
        var colors = new Dictionary<string, string>(english?.Colors ?? new Dictionary<string, string>(), StringComparer.OrdinalIgnoreCase);
        foreach (var (canonical, local) in Entries(root, "colors")) colors[canonical] = local;
        return new SpreadsheetWords(
            Text("true", english?.True), Text("false", english?.False), Text("general", english?.General),
            errors, colors, Entries(root, "colorAliases").ToDictionary(StringComparer.OrdinalIgnoreCase), Letters(root, english),
            Text("dayMonth", DefaultDayMonth), Text("dayMonthYear", DefaultDayMonthYear), new WordMatching().For(tag));
    }

    private static DateLetters Letters(JsonElement root, SpreadsheetWords? english)
    {
        var letters = Entries(root, "dateLetters").ToDictionary();
        char Letter(string name, char? fallback) => letters.TryGetValue(name, out var letter) ? letter[0] : fallback!.Value;
        var known = english?.DateLetters;
        return new DateLetters(
            Letter("day", known?.Day), Letter("month", known?.Month), Letter("year", known?.Year),
            Letter("hour", known?.Hour), Letter("minute", known?.Minute), Letter("second", known?.Second));
    }

    private static IEnumerable<KeyValuePair<string, string>> Entries(JsonElement root, string name) =>
        root.TryGetProperty(name, out var entries)
            ? entries.EnumerateObject().Select(entry => KeyValuePair.Create(entry.Name, entry.Value.GetString()!)).ToList()
            : [];
}
