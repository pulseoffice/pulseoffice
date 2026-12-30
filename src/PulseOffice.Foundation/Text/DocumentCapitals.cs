using System.Buffers;
using System.Globalization;
using System.Text;

namespace PulseOffice.Foundation.Text;

public interface IDocumentCapitals
{
    string Capitals(string text, CultureInfo culture);

    string Initial(string text, CultureInfo culture);

    string Titles(string text, CultureInfo culture);

    string TitlesInPlace(string text, CultureInfo culture);

    char Letter(char letter, CultureInfo culture);

    bool HasOneCase(char letter);
}

public sealed class DocumentCapitals : IDocumentCapitals
{
    private const char ArmenianEv = '\u0587';
    private const string ArmenianEvCapitals = "\u0535\u054e";
    private const string ArmenianEvCapitalized = "\u0535\u057e";

    public string Capitals(string text, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(culture);
        return text.ToUpper(culture).Replace(ArmenianEv.ToString(), ArmenianEvCapitals, StringComparison.Ordinal);
    }

    public string Initial(string text, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(culture);
        if (text.Length == 0 || HasOneCase(text[0])) return text;
        if (text[0] == ArmenianEv) return ArmenianEvCapitalized + text[1..];
        return Rune.DecodeFromUtf16(text, out var first, out var length) == OperationStatus.Done
            ? Rune.ToUpper(first, culture) + text[length..]
            : text;
    }

    public string Titles(string text, CultureInfo culture)
    {
        var titles = TitlesInPlace(text, culture);
        if (!titles.Contains(ArmenianEv, StringComparison.Ordinal)) return titles;
        var written = new StringBuilder(titles.Length + 1);
        for (var index = 0; index < titles.Length; index++)
            if (titles[index] == ArmenianEv && (index == 0 || !char.IsLetterOrDigit(titles[index - 1]))) written.Append(ArmenianEvCapitalized);
            else written.Append(titles[index]);
        return written.ToString();
    }

    public string TitlesInPlace(string text, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(culture);
        var titles = culture.TextInfo.ToTitleCase(text);
        return text.Any(HasOneCase) ? string.Concat(titles.Select((letter, index) => HasOneCase(text[index]) ? text[index] : letter)) : titles;
    }

    public char Letter(char letter, CultureInfo culture) => HasOneCase(letter) ? letter : char.ToUpper(letter, culture);

    public bool HasOneCase(char letter) => letter is >= '\u10d0' and <= '\u10ff';
}
