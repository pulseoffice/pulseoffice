using System.Collections.Frozen;
using System.Globalization;
using System.Text;

namespace PulseOffice.Foundation.Text;

public static class HeadingCase
{
    private const char GreekTonos = '\u0301';
    private const char GreekDialytika = '\u0308';
    private const char DottedCapital = '\u0130';

    private static readonly FrozenSet<string> LatinNames = FrozenSet.Create(
        StringComparer.Ordinal,
        "Basic", "Drive", "dpi", "Folio", "Helvetica", "Linux", "Microsoft", "Office", "ppi", "Unicode", "Windows");

    public static string Capitals(string text) => Capitals(text, CultureInfo.CurrentCulture);

    public static string Capitals(string text, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(culture);
        if (text.Any(IsGeorgian)) return text;
        var capitals = culture.TextInfo.ToUpper('i') == DottedCapital ? WordByWord(text, culture) : text.ToUpper(culture);
        return capitals.Any(IsAccentedGreek) ? WithoutTonos(capitals) : capitals;
    }

    public static string Sentence(string text) => Sentence(text, CultureInfo.CurrentCulture);

    public static string Sentence(string text, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(culture);
        return text.Length == 0 || IsGeorgian(text[0]) ? text : char.ToUpper(text[0], culture) + text[1..];
    }

    private static string WordByWord(string text, CultureInfo culture)
    {
        var capitals = new StringBuilder(text.Length);
        for (var start = 0; start < text.Length;)
        {
            var end = start + 1;
            if (char.IsLetter(text[start]))
                while (end < text.Length && char.IsLetter(text[end])) end++;
            var word = text[start..end];
            capitals.Append(IsLatinName(word) ? word.ToUpperInvariant() : word.ToUpper(culture));
            start = end;
        }
        return capitals.ToString();
    }

    private static bool IsLatinName(string word) => LatinNames.Contains(word) || HasInnerCapital(word);

    private static bool HasInnerCapital(string word)
    {
        for (var index = 1; index < word.Length; index++)
            if (char.IsUpper(word[index]) && char.IsLower(word[index - 1])) return true;
        return false;
    }

    private static bool IsGeorgian(char letter) => letter is >= '\u10d0' and <= '\u10ff';

    private static bool IsAccentedGreek(char letter) => letter is >= '\u0386' and <= '\u038f' or '\u0390' or '\u03b0';

    private static string WithoutTonos(string text)
    {
        var plain = new StringBuilder(text.Length);
        foreach (var letter in text)
        {
            if (!IsAccentedGreek(letter)) plain.Append(letter);
            else plain.Append(string.Concat(letter.ToString().Normalize(NormalizationForm.FormD).Where(part => part is not (GreekTonos or GreekDialytika))));
        }
        return plain.ToString();
    }
}
