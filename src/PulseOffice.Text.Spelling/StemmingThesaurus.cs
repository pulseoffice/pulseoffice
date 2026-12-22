namespace PulseOffice.Text.Spelling;

public sealed class StemmingThesaurus(IThesaurus book, ISpellDictionaryProvider dictionaries) : IThesaurus
{
    public LanguageTag Language => book.Language;

    public IReadOnlyList<ThesaurusMeaning> Lookup(string word)
    {
        var meanings = book.Lookup(word);
        if (meanings.Count > 0 || string.IsNullOrWhiteSpace(word) || dictionaries.For(book.Language) is not { } words) return meanings;
        return [.. words.Stems(word.Trim()).SelectMany(book.Lookup)];
    }
}
