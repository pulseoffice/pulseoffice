using System.Globalization;
using PulseOffice.Foundation.Text;
using Xunit;

namespace PulseOffice.Localization.Tests;

public sealed class LanguageLettersTests
{
    private readonly WordMatching _matching = new();
    private readonly SearchFolding _folding = new();
    private readonly PercentNotation _percents = new();

    [Theory]
    [InlineData("tr", "bilgi", "BİLGİ", true)]
    [InlineData("tr-TR", "satır", "SATIR", true)]
    [InlineData("az", "bilgi", "BİLGİ", true)]
    [InlineData("tr", "BILGI", "BİLGİ", true)]
    [InlineData("tr", "bilgisi", "BİLGİ", false)]
    [InlineData("en", "bilgi", "BİLGİ", false)]
    [InlineData("it", "se", "SE", true)]
    [InlineData("el", "λόγος", "ΛΌΓΟΣ", true)]
    [InlineData("not a language", "a", "A", true)]
    [InlineData(null, "a", "A", true)]
    public void Words_match_by_the_letters_of_their_language(string? language, string first, string second, bool same)
    {
        var match = _matching.For(language);

        Assert.Equal(same, match.Equals(first, second));
        if (same) Assert.Equal(match.GetHashCode(first), match.GetHashCode(second));
    }

    [Fact]
    public void A_table_never_guesses_between_two_words_that_differ_only_in_the_dot()
    {
        var table = new WordTable<int>([new("ILIK", 1), new("İLİK", 2), new("KIRP", 3)], _matching.For("tr"));

        Assert.True(table.TryGet("ILIK", out var exact));
        Assert.Equal(1, exact);
        Assert.False(table.TryGet("ılık", out _));
        Assert.True(table.TryGet("kırp", out var only));
        Assert.Equal(3, only);
    }

    [Theory]
    [InlineData("tr-TR", "Folio ile çizgi", "FOLIO İLE ÇİZGİ")]
    [InlineData("tr-TR", "PulseOffice'i kapat", "PULSEOFFICE'İ KAPAT")]
    [InlineData("tr-TR", "JavaScript ve ışık", "JAVASCRIPT VE IŞIK")]
    [InlineData("az-Latn-AZ", "Microsoft faylı", "MICROSOFT FAYLI")]
    [InlineData("it-IT", "Folio e stili", "FOLIO E STILI")]
    [InlineData("de-DE", "Folio und Größe", "FOLIO UND GRÖßE")]
    [InlineData("el-GR", "Γραμμή", "ΓΡΑΜΜΗ")]
    [InlineData("hy-AM", "Տողեր և սյունակներ", "ՏՈՂԵՐ ԵՎ ՍՅՈՒՆԱԿՆԵՐ")]
    [InlineData("ka-GE", "მწკრივები და სვეტები", "მწკრივები და სვეტები")]
    public void Headings_keep_latin_names_in_every_language(string culture, string text, string expected) =>
        Assert.Equal(expected, HeadingCase.Capitals(text, CultureInfo.GetCultureInfo(culture)));

    [Theory]
    [InlineData("hy-AM", "և այլն", "Եվ այլն")]
    [InlineData("hy-AM", "տող և սյունակ", "Տող և սյունակ")]
    [InlineData("ka-GE", "მწკრივი და სვეტი", "მწკრივი და სვეტი")]
    [InlineData("it-IT", "riga", "Riga")]
    public void Sentences_start_with_a_capital_in_every_language(string culture, string text, string expected) =>
        Assert.Equal(expected, HeadingCase.Sentence(text, CultureInfo.GetCultureInfo(culture)));

    [Theory]
    [InlineData("Satır Ekle", "satir")]
    [InlineData("SATIR", "satır")]
    [InlineData("İçindekiler", "icindekiler")]
    [InlineData("Wstaw kolumnę główną", "glowna")]
    [InlineData("Łącze", "lacze")]
    [InlineData("Đường viền", "duong")]
    [InlineData("Størrelse", "storrelse")]
    [InlineData("Größe", "grosse")]
    [InlineData("Æresliste", "aeres")]
    [InlineData("Λόγος", "λογοσ")]
    [InlineData("Perché", "perche")]
    public void Searches_ignore_marks_and_letters_that_do_not_decompose(string text, string typed)
    {
        Assert.True(_folding.Query(typed).Finds(text));
        Assert.True(_folding.Query(text).Finds(text));
    }

    [Fact]
    public void Searches_take_broken_text_and_empty_queries()
    {
        Assert.True(_folding.Query("a").Finds("\ud800a"));
        Assert.True(_folding.Query("  ").Finds("a"));
        Assert.False(_folding.Query("b").Finds("a"));
        Assert.False(_folding.Query("b").Finds(null));
    }

    [Theory]
    [InlineData("tr-TR", "%50", "50", true)]
    [InlineData("tr-TR", "-%50", "-50", true)]
    [InlineData("eu-ES", "% 50", "50", true)]
    [InlineData("tr-TR", "50%", "50", false)]
    [InlineData("de-DE", "50 %", "50", false)]
    [InlineData("en-US", "%50", null, false)]
    [InlineData("tr-TR", "-%-50", null, false)]
    [InlineData("tr-TR", "50", null, false)]
    public void Percent_is_read_where_the_culture_writes_it(string culture, string text, string? number, bool leading)
    {
        var read = _percents.Read(text, CultureInfo.GetCultureInfo(culture));

        Assert.Equal(number is null ? null : new WrittenPercent(number, leading), read);
    }
}
