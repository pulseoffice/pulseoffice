using PulseOffice.Foundation.Text;

namespace PulseOffice.Text.Spelling;

public interface IWordCaseMatch
{
    string Match(string original, string replacement, string? language = null);
}

public sealed class WordCaseMatch : IWordCaseMatch
{
    private readonly LanguageCultures _cultures = new();

    public string Match(string original, string replacement, string? language = null)
    {
        ArgumentNullException.ThrowIfNull(original);
        ArgumentNullException.ThrowIfNull(replacement);
        var culture = _cultures.Of(language);
        var letters = original.Where(char.IsLetter).ToList();
        if (letters.Count == 0 || replacement.Length == 0) return replacement;
        if (letters.Count > 1 && letters.All(char.IsUpper)) return replacement.ToUpper(culture);
        if (!char.IsUpper(letters[0])) return replacement;
        var first = replacement.IndexOf(replacement.FirstOrDefault(char.IsLetter));
        return first < 0 || char.IsUpper(replacement[first])
            ? replacement
            : string.Concat(replacement.AsSpan(0, first), char.ToUpper(replacement[first], culture).ToString(), replacement.AsSpan(first + 1));
    }
}
