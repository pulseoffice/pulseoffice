using Xunit;

namespace PulseOffice.Text.Spelling.Tests;

public sealed class ThesaurusTermTests
{
    [Theory]
    [InlineData("dwelling (generic term)", "dwelling", "generic term")]
    [InlineData("Bude (ugs.)", "Bude", "ugs.")]
    [InlineData("(ugs.) Kiste", "Kiste", "ugs.")]
    [InlineData("Heim (Oberbegriff) (geh.)", "Heim", "Oberbegriff, geh.")]
    [InlineData("dimora", "dimora", "")]
    [InlineData("(solo nota)", "(solo nota)", "")]
    public void Annotations_are_split_from_the_term_to_insert(string entry, string word, string note)
    {
        var term = new ThesaurusTerm(entry);

        Assert.Equal(word, term.Word);
        Assert.Equal(note, term.Note);
    }

    [Fact]
    public void A_meaning_exposes_its_synonyms_as_terms()
    {
        var meaning = new ThesaurusMeaning("noun", ["automobile", "vehicle (generic term)"]);

        Assert.Equal(["automobile", "vehicle"], meaning.Terms.Select(term => term.Word));
    }

    [Fact]
    public void A_part_of_speech_without_letters_is_no_group()
    {
        var thesaurus = MyThesThesaurus.Parse(LanguageTag.Parse("de"), ["UTF-8", "Haus|1", "-|Gebäude|Heim (ugs.)"]);

        var meaning = Assert.Single(thesaurus.Lookup("Haus"));
        Assert.Equal(string.Empty, meaning.PartOfSpeech);
    }
}
