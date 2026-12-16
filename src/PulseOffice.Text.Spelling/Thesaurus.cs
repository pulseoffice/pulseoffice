namespace PulseOffice.Text.Spelling;

public sealed record ThesaurusMeaning(string PartOfSpeech, IReadOnlyList<string> Synonyms)
{
    public IReadOnlyList<ThesaurusTerm> Terms => [.. Synonyms.Select(synonym => new ThesaurusTerm(synonym))];
}

public sealed record ThesaurusTerm
{
    public ThesaurusTerm(string entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        var word = entry.Trim();
        var notes = new List<string>();
        while (word.Length > 0)
        {
            if (word[^1] == ')' && word.LastIndexOf('(') is var open and > 0)
            {
                notes.Insert(0, word[(open + 1)..^1].Trim());
                word = word[..open].TrimEnd();
            }
            else if (word[0] == '(' && word.IndexOf(')') is var close && close > 0 && close < word.Length - 1)
            {
                notes.Add(word[1..close].Trim());
                word = word[(close + 1)..].TrimStart();
            }
            else break;
        }
        Word = word.Length > 0 ? word : entry.Trim();
        Note = word.Length > 0 ? string.Join(", ", notes.Where(note => note.Length > 0)) : string.Empty;
    }

    public string Word { get; }

    public string Note { get; }

    public bool IsFragment => Word.EndsWith('…') || Word.EndsWith("...", StringComparison.Ordinal) || Word.StartsWith('…') || Word.StartsWith("...", StringComparison.Ordinal);
}

public interface IThesaurus
{
    LanguageTag Language { get; }

    IReadOnlyList<ThesaurusMeaning> Lookup(string word);
}

public interface IThesaurusProvider
{
    IThesaurus? For(LanguageTag language);

    Task<IThesaurus?> ForAsync(LanguageTag language, CancellationToken ct) => Task.Run(() => For(language), ct);
}

public sealed class MyThesThesaurus : IThesaurus
{
    private readonly Dictionary<string, List<ThesaurusMeaning>> _entries =
        new(StringComparer.InvariantCultureIgnoreCase);

    private MyThesThesaurus(LanguageTag language) => Language = language;

    public LanguageTag Language { get; }

    public static MyThesThesaurus Parse(LanguageTag language, IEnumerable<string> lines)
    {
        ArgumentNullException.ThrowIfNull(language);
        ArgumentNullException.ThrowIfNull(lines);

        var thesaurus = new MyThesThesaurus(language);

        string? headword = null;
        var remaining = 0;
        var first = true;

        foreach (var raw in lines)
        {
            var line = raw.TrimEnd();
            if (line.Length == 0) continue;

            if (first)
            {
                first = false;
                if (!line.Contains('|', StringComparison.Ordinal)) continue;
            }

            if (remaining == 0)
            {
                var separator = line.LastIndexOf('|');

                if (separator < 0
                    || !int.TryParse(
                        line[(separator + 1)..],
                        System.Globalization.NumberStyles.Integer,
                        System.Globalization.CultureInfo.InvariantCulture,
                        out remaining)
                    || remaining <= 0)
                {
                    headword = null;
                    remaining = 0;
                    continue;
                }

                headword = line[..separator];
                thesaurus._entries.TryAdd(headword, []);
                continue;
            }

            remaining--;

            if (headword is null) continue;

            var parts = line.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (parts.Length == 0) continue;

            var part = parts[0].Trim('(', ')');
            if (!part.Any(char.IsLetter)) part = string.Empty;
            var synonyms = parts.Skip(1).Where(word => word.Length > 0 && !new ThesaurusTerm(word).IsFragment).ToList();

            if (synonyms.Count > 0)
                thesaurus._entries[headword].Add(new ThesaurusMeaning(part, synonyms));
        }

        return thesaurus;
    }

    public IReadOnlyList<ThesaurusMeaning> Lookup(string word) =>
        string.IsNullOrWhiteSpace(word) || !_entries.TryGetValue(word.Trim(), out var meanings)
            ? []
            : meanings;
}
