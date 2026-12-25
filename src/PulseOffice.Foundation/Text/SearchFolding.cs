using System.Globalization;
using System.Text;

namespace PulseOffice.Foundation.Text;

public interface ISearchFolding
{
    string Fold(string text);

    ISearchQuery Query(string? typed);
}

public interface ISearchQuery
{
    bool IsEmpty { get; }

    bool Finds(string? text);

    bool Begins(string? text);

    bool Is(string? text);
}

public sealed class SearchFolding : ISearchFolding
{
    private readonly Dictionary<char, string> _letters = new()
    {
        ['\u0131'] = "i", ['\u0142'] = "l", ['\u0111'] = "d", ['\u00f0'] = "d", ['\u00f8'] = "o", ['\u0127'] = "h", ['\u0167'] = "t",
        ['\u014b'] = "n", ['\u0259'] = "e", ['\u00df'] = "ss", ['\u00e6'] = "ae", ['\u0153'] = "oe", ['\u00fe'] = "th", ['\u03c2'] = "\u03c3",
    };

    public string Fold(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var decomposed = WellFormed(text.Replace("...", "\u2026", StringComparison.Ordinal)).Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);

        foreach (var character in decomposed)
        {
            if (character < '\u0080')
            {
                builder.Append(char.ToLowerInvariant(character));
                continue;
            }
            if (CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark) continue;
            var lower = char.ToLowerInvariant(character);
            if (lower == '\u2026') builder.Append(' ');
            else if (_letters.TryGetValue(lower, out var plain)) builder.Append(plain);
            else builder.Append(lower);
        }

        return builder.ToString().Normalize(NormalizationForm.FormC).Trim();
    }

    public ISearchQuery Query(string? typed) => new FoldedQuery(this, Fold(typed ?? string.Empty));

    private static string WellFormed(string text) =>
        text.Any(char.IsSurrogate) ? string.Concat(text.EnumerateRunes()) : text;

    private sealed class FoldedQuery(SearchFolding folding, string wanted) : ISearchQuery
    {
        public bool IsEmpty => wanted.Length == 0;

        public bool Finds(string? text) => IsEmpty || text is not null && folding.Fold(text).Contains(wanted, StringComparison.Ordinal);

        public bool Begins(string? text) => IsEmpty || text is not null && folding.Fold(text).StartsWith(wanted, StringComparison.Ordinal);

        public bool Is(string? text) => text is not null && folding.Fold(text) == wanted;
    }
}
