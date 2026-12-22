using Xunit;

namespace PulseOffice.Text.Spelling.Tests;

public sealed class Round351ThesaurusStemTests
{
    private static readonly LanguageTag Spanish = LanguageTag.Parse("es-ES");

    private sealed class Book : IThesaurus
    {
        public LanguageTag Language => Spanish;

        public IReadOnlyList<ThesaurusMeaning> Lookup(string word) => word switch
        {
            "casar" => [new ThesaurusMeaning("(verbo)", ["anular"])],
            "casa" => [new ThesaurusMeaning("(nombre)", ["hogar", "casa (grande)"])],
            "Haus" => [new ThesaurusMeaning(string.Empty, ["Haus (eingeschossiges)", "Gebäude"])],
            _ => [],
        };
    }

    private sealed class Words : ISpellDictionary
    {
        public LanguageTag Language => Spanish;

        public bool Check(string word) => true;

        public IReadOnlyList<string> Suggest(string word) => [];

        public IReadOnlyList<string> Stems(string word) => word == "casas" ? ["casar", "casa"] : [];
    }

    private sealed class Provider : ISpellDictionaryProvider
    {
        public IReadOnlyList<LanguageTag> Available => [Spanish];

        public ISpellDictionary? For(LanguageTag language) => new Words();

        public void Refresh()
        {
        }
    }

    [Fact]
    public void The_stem_the_word_starts_with_comes_first_and_each_meaning_names_its_base_word()
    {
        var meanings = new StemmingThesaurus(new Book(), new Provider()).Lookup("casas");

        Assert.Equal(["casa (nombre)", "casar (verbo)"], meanings.Select(meaning => meaning.PartOfSpeech));
        Assert.Equal(["hogar"], meanings[0].Synonyms);
    }

    [Fact]
    public void The_looked_up_word_is_not_its_own_synonym()
    {
        Assert.Equal(["Gebäude"], Assert.Single(new StemmingThesaurus(new Book(), new Provider()).Lookup("Haus")).Synonyms);
    }
}
