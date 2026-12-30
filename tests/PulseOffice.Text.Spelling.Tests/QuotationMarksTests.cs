using PulseOffice.Foundation.Languages;
using Xunit;

namespace PulseOffice.Text.Spelling.Tests;

public sealed class QuotationMarksTests
{
    private static readonly AutoCorrect Corrector = new(new AutoCorrectFixture().Table, new WordTokenizer());
    private static readonly WordBoundaryCorrection Boundary = new(Corrector);

    private static readonly AutoCorrectOptions Quotes = AutoCorrectOptions.Default with
    {
        Replacements = false,
        CapitaliseFirstLetter = false,
        FixTwoInitialCapitals = false,
        Dashes = false,
    };

    [Theory]
    [InlineData("en-US", "say \"yes\" now", "say “yes” now")]
    [InlineData("de-DE", "\"ja\" 'nein'", "„ja“ ‚nein‘")]
    [InlineData("de-CH", "\"ja\"", "«ja»")]
    [InlineData("pl-PL", "\"tak\"", "„tak”")]
    [InlineData("fi-FI", "\"ei\" ja \"on\"", "”ei” ja ”on”")]
    [InlineData("fr-FR", "\"oui\" et \"non\"", "«\u202Foui\u202F» et «\u202Fnon\u202F»")]
    [InlineData("fr-FR", "\" oui \" et", "«\u202Foui\u202F» et")]
    [InlineData("it-IT", "l'amico \"vero\"", "l’amico «vero»")]
    [InlineData("ja-JP", "彼は\"はい\"と", "彼は「はい」と")]
    [InlineData("zh-TW", "他說\"好\"。", "他說「好」。")]
    [InlineData("sr-RS", "\"да\"", "„да”")]
    [InlineData("he-IL", "צה\"ל \"שלום\" צ'יפס", "צה\"ל ”שלום” צ'יפס")]
    [InlineData("nl-NL", "'s ochtends in '98", "’s ochtends in ’98")]
    [InlineData("en-US", "'tis the dogs' 'best' don't", "’tis the dogs’ ‘best’ don’t")]
    [InlineData("de-DE", "“yes\" und „ja\"", "“yes” und „ja“")]
    [InlineData("pl-PL", "«tak\"", "«tak»")]
    [InlineData("en-US", "5\" and 5' and \"\"", "5\" and 5' and “”")]
    [InlineData("en-US", "see http://a.b/it's/x", "see http://a.b/it's/x")]
    public void Straight_marks_follow_the_language(string language, string typed, string expected) =>
        Assert.Equal(expected, Corrector.Apply(typed, Quotes with { Language = language }));

    [Theory]
    [InlineData("fr-FR", "il dit \"oui\" ici", "il dit «\u202Foui\u202F» ici")]
    [InlineData("fr-FR", "il dit \" oui \" ici", "il dit «\u202Foui\u202F» ici")]
    [InlineData("de-DE", "er sagt \"geht's gut\" und ", "er sagt „geht’s gut“ und ")]
    [InlineData("sv-SE", "han sa \"ja\" nu", "han sa ”ja” nu")]
    [InlineData("he-IL", "צה\"ל ", "צה\"ל ")]
    public void Typing_letter_by_letter_gives_the_same_marks(string language, string typed, string expected)
    {
        var text = string.Empty;
        foreach (var letter in typed)
        {
            var before = text;
            text += letter;
            if (Boundary.AfterTyping(before, text, text.Length, Quotes with { Language = language }) is not { } correction) continue;
            text = correction.Text;
            Assert.Equal(text.Length, correction.Caret);
        }

        Assert.Equal(expected, text);
    }

    [Theory]
    [InlineData("ka-GE", "გამარჯობა. როგორ ხარ", "გამარჯობა. როგორ ხარ")]
    [InlineData("hy-AM", "և այո. և ոչ", "Եվ այո. Եվ ոչ")]
    [InlineData("tr-TR", "iyi. ilk", "İyi. İlk")]
    [InlineData("de-DE", "\"ja.\" nein", "„Ja.“ Nein")]
    public void Sentences_start_as_the_language_writes_them(string language, string typed, string expected) =>
        Assert.Equal(expected, Corrector.Apply(typed, AutoCorrectOptions.Default with { Replacements = false, Language = language }));

    [Fact]
    public void Georgian_sentences_need_no_capital() =>
        Assert.Empty(new SentenceStartRule().Find("გამარჯობა. როგორ ხარ", LanguageTag.Parse("ka-GE")));

    [Theory]
    [InlineData("Ab", "როგორ", "ka-GE", "როგორ")]
    [InlineData("Ab", "և", "hy-AM", "Եվ")]
    [InlineData("AB", "արև", "hy-AM", "ԱՐԵՎ")]
    public void A_replacement_takes_the_capitals_of_the_word(string original, string replacement, string language, string expected) =>
        Assert.Equal(expected, new WordCaseMatch().Match(original, replacement, language));

    [Fact]
    public void Every_language_of_the_table_has_its_marks()
    {
        using var stream = typeof(QuotationMarks).Assembly.GetManifestResourceStream("PulseOffice.Text.Spelling.QuotationMarks.json")!;
        using var document = System.Text.Json.JsonDocument.Parse(stream);
        var known = document.RootElement.EnumerateObject().Select(entry => entry.Name).ToHashSet();

        Assert.Superset(LanguageTable.Shared.All.Select(language => language.Tag).ToHashSet(), known);
    }
}
