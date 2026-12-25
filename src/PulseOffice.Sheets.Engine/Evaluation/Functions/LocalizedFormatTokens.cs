using System.Text;
using PulseOffice.Sheets.Formatting;

namespace PulseOffice.Sheets.Engine.Evaluation.Functions;

public interface ILocalizedFormatTokens
{
    string ToCanonical(string format);
}

public sealed class LocalizedFormatTokens(ISpreadsheetLocale locale, ILocalFormatSeparators separators) : ILocalizedFormatTokens
{
    private const string CanonicalDateLetters = "dmyhs";
    private const string CanonicalGeneral = "General";

    private static readonly string[] Keywords = ["AM/PM", "A/P"];

    public string ToCanonical(string format)
    {
        ArgumentNullException.ThrowIfNull(format);
        format = separators.Canonical(format);
        var words = SpreadsheetVocabulary.Shared.For(locale.Culture.Name);
        var letters = LocalLetters(words.DateLetters);
        if (letters.Count == 0 && words.General == CanonicalGeneral) return format;

        var sections = Split(format);
        return string.Join(';', sections.Select(section => Translate(section, letters, words)));
    }

    private static Dictionary<char, char> LocalLetters(DateLetters local)
    {
        var letters = new Dictionary<char, char>();
        foreach (var (written, canonical) in new[] { (local.Year, 'y'), (local.Day, 'd'), (local.Month, 'm'), (local.Hour, 'h'), (local.Minute, 'm'), (local.Second, 's') })
            if (written != canonical) letters.TryAdd(written, canonical);
        return letters;
    }

    private static List<string> Split(string format)
    {
        var sections = new List<string>();
        var current = new StringBuilder();
        var quoted = false;
        for (var index = 0; index < format.Length; index++)
        {
            var character = format[index];
            if (character == '"') quoted = !quoted;
            if (!quoted && character == '\\' && index + 1 < format.Length)
            {
                current.Append(character).Append(format[++index]);
                continue;
            }

            if (!quoted && character == ';')
            {
                sections.Add(current.ToString());
                current.Clear();
                continue;
            }

            current.Append(character);
        }

        sections.Add(current.ToString());
        return sections;
    }

    private static string Translate(string section, Dictionary<char, char> letters, SpreadsheetWords words)
    {
        var written = Literals(section, words).ToList();
        var isLocal = written.Any(character => letters.ContainsKey(char.ToLowerInvariant(character)))
            && !(letters.ContainsValue('y') && written.Any(character => character is 'y' or 'Y'));

        var result = new StringBuilder(section.Length);
        var index = 0;
        while (index < section.Length)
        {
            var character = section[index];
            if (character == '"')
            {
                var end = section.IndexOf('"', index + 1);
                end = end < 0 ? section.Length : end + 1;
                result.Append(section, index, end - index);
                index = end;
            }
            else if (character == '[')
            {
                var end = section.IndexOf(']', index + 1);
                end = end < 0 ? section.Length : end + 1;
                result.Append(section, index, end - index);
                index = end;
            }
            else if (character == '\\' && index + 1 < section.Length)
            {
                result.Append(section, index, 2);
                index += 2;
            }
            else if (words.GeneralLengthAt(section, index) is > 0 and var general)
            {
                result.Append(CanonicalGeneral);
                index += general;
            }
            else if (KeywordAt(section, index) is { } keyword)
            {
                result.Append(keyword);
                index += keyword.Length;
            }
            else
            {
                var lower = char.ToLowerInvariant(character);
                result.Append(!isLocal ? character : letters.TryGetValue(lower, out var canonical) ? canonical : CanonicalDateLetters.Contains(lower) ? lower : character);
                index++;
            }
        }

        return result.ToString();
    }

    private static string? KeywordAt(string section, int index) =>
        Keywords.FirstOrDefault(keyword => string.Compare(section, index, keyword, 0, keyword.Length, StringComparison.OrdinalIgnoreCase) == 0) is { } found
            ? section.Substring(index, found.Length)
            : null;

    private static IEnumerable<char> Literals(string section, SpreadsheetWords words)
    {
        var quoted = false;
        var bracketed = false;
        for (var index = 0; index < section.Length; index++)
        {
            var character = section[index];
            if (character == '"' && !bracketed) { quoted = !quoted; continue; }
            if (quoted) continue;
            if (character == '[') { bracketed = true; continue; }
            if (character == ']') { bracketed = false; continue; }
            if (bracketed) continue;
            if (character == '\\') { index++; continue; }
            if (words.GeneralLengthAt(section, index) is > 0 and var general) { index += general - 1; continue; }
            if (KeywordAt(section, index) is { } keyword) { index += keyword.Length - 1; continue; }
            yield return character;
        }
    }
}
