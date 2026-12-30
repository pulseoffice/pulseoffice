using PulseOffice.Foundation.Languages;
using Xunit;

namespace PulseOffice.Text.Spelling.Tests;

public sealed class OrdinalNumbersTests
{
    private readonly AutoCorrect _corrector = new(new AutoCorrectFixture().Table, new WordTokenizer());

    [Theory]
    [InlineData("nb-NO", "Oslo, 1. januar 2027", true)]
    [InlineData("de-DE", "Am 3. januar", true)]
    [InlineData("sr-Latn-RS", "Dana 1. januara", true)]
    [InlineData("lv-LV", "Rīga, 2027. gada 1. janvāris", true)]
    [InlineData("en-US", "It was 1999. then", false)]
    [InlineData("nb-NO", "Ferdig. januar", false)]
    public void A_dot_after_an_ordinal_does_not_end_the_sentence(string language, string text, bool ordinal)
    {
        Assert.Equal(ordinal, !new SentenceStartRule().Find(text, LanguageTag.Parse(language)).Any());
        Assert.Equal(ordinal, _corrector.Apply(text, new AutoCorrectOptions { Language = language, Replacements = false }) == text);
    }
}
