using System.Globalization;
using PulseOffice.Text.Spelling;
using Xunit;

namespace PulseOffice.Text.Spelling.Tests;

public sealed class TextLanguageCapitalsTests : IDisposable
{
    private readonly CultureInfo _before = CultureInfo.CurrentCulture;
    private readonly AutoCorrect _corrector = new(new AutoCorrectFixture().Table, new WordTokenizer());
    private readonly GrammarChecker _grammar = new([new RepeatedWordRule(), new SentenceStartRule()]);

    public void Dispose() => CultureInfo.CurrentCulture = _before;

    [Theory]
    [InlineData("en-US", "tr-TR", "ince. ışık", "İnce. Işık")]
    [InlineData("tr-TR", "en-US", "in there. it", "In there. It")]
    [InlineData("tr-TR", "it-IT", "ieri", "Ieri")]
    [InlineData("en-US", "tr-TR", "Bİr", "Bir")]
    [InlineData("tr-TR", "de-DE", "DIenst", "Dienst")]
    public void Autocorrect_follows_the_language_of_the_text(string interfaceCulture, string language, string text, string expected)
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(interfaceCulture);

        Assert.Equal(expected, _corrector.Apply(text, new AutoCorrectOptions { Language = language, Replacements = false }));
    }

    [Theory]
    [InlineData("tr", "Tamam. iyi", "sentenceCapital", "İyi")]
    [InlineData("en", "Done. it", "sentenceCapital", "It")]
    [InlineData("tr", "İki iki kez", "repeatedWord", "İki")]
    [InlineData("it", "Il il cane", "repeatedWord", "Il")]
    public void Grammar_follows_the_language_of_the_text(string language, string text, string rule, string suggestion)
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("it-IT");
        var issue = Assert.Single(_grammar.Check(text, LanguageTag.Parse(language)));

        Assert.Equal((rule, suggestion), (issue.Rule, issue.Suggestions[0]));
    }

    [Theory]
    [InlineData("ılık ilik")]
    [InlineData("the then")]
    [InlineData("12 12")]
    public void Different_words_are_not_repeated(string text) =>
        Assert.Empty(_grammar.Check(text, LanguageTag.Parse("tr")));

    [Fact]
    public void Three_equal_words_are_one_issue()
    {
        var issue = Assert.Single(_grammar.Check("no the the the end", LanguageTag.Parse("en")));

        Assert.Equal((3, 7), (issue.Span.Start, issue.Span.Length));
    }

    [Theory]
    [InlineData("Güzel", "iyi", "tr", "İyi")]
    [InlineData("GÜZEL", "ılık", "tr", "ILIK")]
    [InlineData("Fine", "ideal", "en", "Ideal")]
    public void A_synonym_takes_the_capitals_of_its_language(string original, string synonym, string language, string expected) =>
        Assert.Equal(expected, new WordCaseMatch().Match(original, synonym, language));
}
