using System.Collections.Frozen;
using System.Globalization;
using System.Resources;
using System.Text;
using System.Text.Json;

namespace PulseOffice.Foundation.Text;

public interface ILanguageDatePatterns
{
    string DayMonthYear(CultureInfo culture);

    string MonthYear(CultureInfo culture);

    string MonthShortYear(CultureInfo culture);

    string Render(DateTime moment, string pattern, CultureInfo culture);
}

public sealed class LanguageDatePatterns : ILanguageDatePatterns
{
    private const string ResourceName = "PulseOffice.Foundation.DatePatterns.json";
    private const string Usual = "d MMMM yyyy";
    private const string LongMonth = "MMMM";

    private static readonly Lazy<FrozenDictionary<string, string>> Corrections = new(Load);

    public string DayMonthYear(CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        if (Corrections.Value.TryGetValue(culture.TwoLetterISOLanguageName, out var corrected)) return corrected;
        return culture.DateTimeFormat.GetAllDateTimePatterns('D').FirstOrDefault(pattern => !pattern.Contains("ddd", StringComparison.Ordinal)) ?? Usual;
    }

    public string MonthYear(CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        return culture.DateTimeFormat.YearMonthPattern;
    }

    public string MonthShortYear(CultureInfo culture) => MonthYear(culture).Replace("yyyy", "yy", StringComparison.Ordinal);

    public string Render(DateTime moment, string pattern, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(pattern);
        ArgumentNullException.ThrowIfNull(culture);
        return moment.ToString(pattern.Contains(LongMonth, StringComparison.Ordinal) ? WithMonthAlone(moment, pattern, culture) : pattern, culture);
    }

    private static string WithMonthAlone(DateTime moment, string pattern, CultureInfo culture)
    {
        var written = new StringBuilder(pattern.Length);
        for (var index = 0; index < pattern.Length;)
        {
            var length = Length(pattern, index);
            var part = pattern.AsSpan(index, length);
            if (part is "d" or "dd") return pattern;
            if (part is LongMonth) written.Append('"').Append(culture.DateTimeFormat.GetMonthName(moment.Month)).Append('"');
            else written.Append(part);
            index += length;
        }
        return written.ToString();
    }

    private static int Length(string pattern, int index)
    {
        var letter = pattern[index];
        if (letter == '\\') return Math.Min(2, pattern.Length - index);
        if (letter is '\'' or '"') return pattern.IndexOf(letter, index + 1) is > 0 and var end ? end - index + 1 : pattern.Length - index;
        var length = 1;
        while (index + length < pattern.Length && pattern[index + length] == letter) length++;
        return length;
    }

    private static FrozenDictionary<string, string> Load()
    {
        using var stream = typeof(LanguageDatePatterns).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new MissingManifestResourceException($"Missing resource {ResourceName}.");
        using var document = JsonDocument.Parse(stream);
        return document.RootElement.EnumerateObject().ToFrozenDictionary(
            entry => entry.Name, entry => entry.Value.GetProperty("long").GetString()!, StringComparer.Ordinal);
    }
}
