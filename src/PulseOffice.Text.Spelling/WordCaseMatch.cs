namespace PulseOffice.Text.Spelling;

public interface IWordCaseMatch
{
    string Match(string original, string replacement);
}

public sealed class WordCaseMatch : IWordCaseMatch
{
    public string Match(string original, string replacement)
    {
        ArgumentNullException.ThrowIfNull(original);
        ArgumentNullException.ThrowIfNull(replacement);
        var letters = original.Where(char.IsLetter).ToList();
        if (letters.Count == 0 || replacement.Length == 0) return replacement;
        if (letters.Count > 1 && letters.All(char.IsUpper)) return replacement.ToUpperInvariant();
        if (!char.IsUpper(letters[0])) return replacement;
        var first = replacement.IndexOf(replacement.FirstOrDefault(char.IsLetter));
        return first < 0 || char.IsUpper(replacement[first])
            ? replacement
            : string.Concat(replacement.AsSpan(0, first), char.ToUpperInvariant(replacement[first]).ToString(), replacement.AsSpan(first + 1));
    }
}
