using System.Text;

namespace PulseOffice.Sheets.Formatting;

public sealed class FormatCodeVocabulary(ISpreadsheetVocabulary words)
{
    private const char CanonicalMinute = 'm';

    private static readonly string[] ProtectedKeywords = ["AM/PM", "A/P"];

    public FormatCodeVocabulary() : this(SpreadsheetVocabulary.Shared)
    {
    }

    public IReadOnlyList<string> SupportedLanguages => words.Languages;

    public string ToCanonical(string code, string language)
    {
        ArgumentNullException.ThrowIfNull(code);
        return Translate(code, words.For(language), words.English, words.CanonicalColor, new HashSet<int>());
    }

    public string ToLanguage(string canonicalCode, string language)
    {
        ArgumentNullException.ThrowIfNull(canonicalCode);
        var local = words.For(language);
        var minutes = local.DateLetters.Minute == local.DateLetters.Month ? new HashSet<int>() : Minutes(canonicalCode, words.English);
        return Translate(canonicalCode, words.English, local, name => local.Colors.GetValueOrDefault(name.Trim()), minutes);
    }

    private static string Translate(string code, SpreadsheetWords source, SpreadsheetWords target, Func<string, string?> color, HashSet<int> minutes)
    {
        var (from, to) = (source.DateLetters, target.DateLetters);
        var result = new StringBuilder(code.Length);
        foreach (var (kind, start, length) in Pieces(code, source))
        {
            if (kind == PieceKind.Letter) result.Append(minutes.Contains(start) ? Cased(to.Minute, code[start]) : Letter(code[start], from, to));
            else if (kind == PieceKind.Bracket) result.Append(Bracket(code.Substring(start + 1, length - 2), from, to, color));
            else if (kind == PieceKind.General) result.Append(target.General);
            else result.Append(code, start, length);
        }
        return result.ToString();
    }

    private enum PieceKind
    {
        Literal,
        Letter,
        Bracket,
        General,
    }

    private static IEnumerable<(PieceKind Kind, int Start, int Length)> Pieces(string code, SpreadsheetWords source)
    {
        for (var index = 0; index < code.Length;)
        {
            var (kind, length) = PieceAt(code, index, source);
            yield return (kind, index, length);
            index += length;
        }
    }

    private static (PieceKind Kind, int Length) PieceAt(string code, int index, SpreadsheetWords source)
    {
        switch (code[index])
        {
            case '"':
                var quote = code.IndexOf('"', index + 1);
                return (PieceKind.Literal, quote < 0 ? code.Length - index : quote - index + 1);
            case '\\' when index + 1 < code.Length:
                return (PieceKind.Literal, 2);
            case '[':
                var close = code.IndexOf(']', index);
                return close < 0 ? (PieceKind.Literal, 1) : (PieceKind.Bracket, close - index + 1);
        }
        if (source.GeneralLengthAt(code, index) is > 0 and var general) return (PieceKind.General, general);
        var keyword = ProtectedKeywords.FirstOrDefault(word => string.Compare(code, index, word, 0, word.Length, StringComparison.OrdinalIgnoreCase) == 0);
        return keyword is null ? (PieceKind.Letter, 1) : (PieceKind.Literal, keyword.Length);
    }

    private static HashSet<int> Minutes(string code, SpreadsheetWords source)
    {
        var letters = new List<(char Letter, int Start)>();
        foreach (var (kind, start, length) in Pieces(code, source))
        {
            if (kind == PieceKind.Letter && char.ToLowerInvariant(code[start]) is 'd' or 'm' or 'y' or 'h' or 's') letters.Add((char.ToLowerInvariant(code[start]), start));
            else if (kind == PieceKind.Bracket && length > 2 && char.ToLowerInvariant(code[start + 1]) is 'h' or 'm' or 's') letters.Add((char.ToLowerInvariant(code[start + 1]), start));
        }

        var minutes = new HashSet<int>();
        for (var first = 0; first < letters.Count;)
        {
            var next = first;
            while (next < letters.Count && letters[next].Letter == letters[first].Letter) next++;
            var isMinute = letters[first].Letter == CanonicalMinute
                && (first > 0 && letters[first - 1].Letter == 'h' || next < letters.Count && letters[next].Letter == 's');
            if (isMinute) minutes.UnionWith(letters.Skip(first).Take(next - first).Select(letter => letter.Start));
            first = next;
        }
        return minutes;
    }

    private static string Bracket(string content, DateLetters from, DateLetters to, Func<string, string?> color)
    {
        if (color(content) is { } mapped) return $"[{mapped}]";
        if (content.Length == 0 || content.Any(letter => char.ToLowerInvariant(letter) != char.ToLowerInvariant(content[0]))) return $"[{content}]";
        var first = char.ToLowerInvariant(content[0]);
        char? elapsed = first == from.Hour ? to.Hour : first == from.Minute ? to.Minute : first == from.Second ? to.Second : null;
        return elapsed is { } letter ? $"[{string.Concat(content.Select(written => Cased(letter, written)))}]" : $"[{content}]";
    }

    private static char Letter(char written, DateLetters from, DateLetters to)
    {
        var lower = char.ToLowerInvariant(written);
        char? translated =
            lower == from.Day ? to.Day :
            lower == from.Year ? to.Year :
            lower == from.Month ? to.Month :
            lower == from.Hour ? to.Hour :
            lower == from.Minute ? to.Minute :
            lower == from.Second ? to.Second :
            null;
        return translated is { } letter ? Cased(letter, written) : written;
    }

    private static char Cased(char letter, char written) => char.IsUpper(written) ? char.ToUpperInvariant(letter) : letter;
}
