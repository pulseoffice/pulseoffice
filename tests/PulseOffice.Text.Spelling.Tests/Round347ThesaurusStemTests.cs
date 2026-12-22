using Xunit;

namespace PulseOffice.Text.Spelling.Tests;

public sealed class Round347ThesaurusStemTests
{
    private static readonly LanguageTag Italian = LanguageTag.Parse("it-IT");

    private sealed class Book : IThesaurus
    {
        public LanguageTag Language => Italian;

        public IReadOnlyList<ThesaurusMeaning> Lookup(string word) =>
            word == "casa" ? [new ThesaurusMeaning("s.", ["abitazione"])] : [];
    }

    private sealed class Words : ISpellDictionary
    {
        public LanguageTag Language => Italian;

        public bool Check(string word) => true;

        public IReadOnlyList<string> Suggest(string word) => [];

        public IReadOnlyList<string> Stems(string word) => word == "case" ? ["casa"] : [];
    }

    private sealed class Provider : ISpellDictionaryProvider
    {
        public IReadOnlyList<LanguageTag> Available => [Italian];

        public ISpellDictionary? For(LanguageTag language) => new Words();

        public void Refresh()
        {
        }
    }

    [Fact]
    public void An_inflected_form_finds_the_synonyms_of_its_stem()
    {
        var thesaurus = new StemmingThesaurus(new Book(), new Provider());

        Assert.Equal("abitazione", Assert.Single(Assert.Single(thesaurus.Lookup("case")).Synonyms));
        Assert.Empty(thesaurus.Lookup("tavolo"));
    }
}
