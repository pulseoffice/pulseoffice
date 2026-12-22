namespace PulseOffice.Text.Spelling;

public sealed class StemmingThesaurus(IThesaurus book, ISpellDictionaryProvider dictionaries) : IThesaurus
{
    public LanguageTag Language => book.Language;

    public IReadOnlyList<ThesaurusMeaning> Lookup(string word)
    {
        var direct = Without(word, book.Lookup(word));
        if (direct.Count > 0 || string.IsNullOrWhiteSpace(word) || dictionaries.For(book.Language) is not { } words) return direct;
        var trimmed = word.Trim();
        return [.. words.Stems(trimmed)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(stem => trimmed.StartsWith(stem, StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(stem => SharedPrefix(trimmed, stem))
            .SelectMany(stem => Without(stem, book.Lookup(stem)).Select(meaning => meaning with { PartOfSpeech = Headed(stem, meaning.PartOfSpeech) }))];
    }

    private string Headed(string stem, string partOfSpeech) =>
        string.IsNullOrWhiteSpace(partOfSpeech) ? stem : stem + " " + partOfSpeech.Trim();

    private int SharedPrefix(string first, string second)
    {
        var length = 0;
        while (length < first.Length && length < second.Length && char.ToLowerInvariant(first[length]) == char.ToLowerInvariant(second[length])) length++;
        return length;
    }

    private IReadOnlyList<ThesaurusMeaning> Without(string head, IReadOnlyList<ThesaurusMeaning> meanings) =>
        [.. meanings
            .Select(meaning => meaning with { Synonyms = [.. meaning.Synonyms.Where(synonym => !string.Equals(new ThesaurusTerm(synonym).Word, head.Trim(), StringComparison.OrdinalIgnoreCase))] })
            .Where(meaning => meaning.Synonyms.Count > 0)];
}
