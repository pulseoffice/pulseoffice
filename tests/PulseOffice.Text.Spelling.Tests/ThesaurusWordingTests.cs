using Xunit;

namespace PulseOffice.Text.Spelling.Tests;

public sealed class ThesaurusWordingTests
{
    [Fact]
    public void Prefix_fragments_ending_in_an_ellipsis_are_not_offered()
    {
        var thesaurus = MyThesThesaurus.Parse(LanguageTag.Parse("de"),
            ["UTF-8", "Haus|1", "(Substantiv)|Gebäude|Haus...|Betriebs… (ugs.)|Bau"]);

        Assert.Equal(["Gebäude", "Bau"], thesaurus.Lookup("Haus").Single().Synonyms);
    }

    [Theory]
    [InlineData("House", "home", "Home")]
    [InlineData("HOUSE", "home", "HOME")]
    [InlineData("house", "home", "home")]
    [InlineData("Haus", "Gebäude", "Gebäude")]
    [InlineData("A", "one", "One")]
    public void A_synonym_takes_the_capitalisation_of_the_word_it_replaces(string original, string synonym, string expected) =>
        Assert.Equal(expected, new WordCaseMatch().Match(original, synonym));
}
