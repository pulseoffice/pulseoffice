using PulseOffice.Sheets.Formatting;
using Xunit;

namespace PulseOffice.Sheets.Tests;

public class FormatCodeVocabularyTests
{
    private readonly FormatCodeVocabulary _vocabulary = new();

    [Fact]
    public void LeCinqueLingueSonoDichiarate() =>
        Assert.Subset(_vocabulary.SupportedLanguages.ToHashSet(), new HashSet<string> { "en", "it", "de", "es", "fr" });

    [Theory]
    [InlineData("it", "gg/mm/aaaa")]
    [InlineData("de", "tt/mm/jjjj")]
    [InlineData("fr", "jj/mm/aaaa")]
    [InlineData("es", "dd/mm/aaaa")]
    [InlineData("ca", "dd/mm/aaaa")]
    [InlineData("pt-PT", "dd/mm/aaaa")]
    [InlineData("nl", "dd/mm/jjjj")]
    [InlineData("sv", "dd/mm/åååå")]
    [InlineData("nb", "dd/mm/åååå")]
    [InlineData("nn", "dd/mm/åååå")]
    [InlineData("tr", "gg/aa/yyyy")]
    [InlineData("da", "dd/mm/åååå")]
    [InlineData("en", "dd/mm/yyyy")]
    [InlineData("eu", "dd/mm/yyyy")]
    [InlineData("is", "dd/mm/yyyy")]
    [InlineData("fo", "dd/mm/yyyy")]
    [InlineData("lb", "dd/mm/yyyy")]
    [InlineData("sq", "dd/mm/yyyy")]
    [InlineData("mt", "dd/mm/yyyy")]
    [InlineData("ga", "dd/mm/yyyy")]
    [InlineData("cy", "dd/mm/yyyy")]
    [InlineData("gd", "dd/mm/yyyy")]
    [InlineData("br", "dd/mm/yyyy")]
    [InlineData("az", "dd/mm/yyyy")]
    [InlineData("hy", "dd/mm/yyyy")]
    [InlineData("eo", "dd/mm/yyyy")]
    [InlineData("ka", "dd/mm/yyyy")]
    [InlineData("bn", "dd/mm/yyyy")]
    [InlineData("mr", "dd/mm/yyyy")]
    [InlineData("ne", "dd/mm/yyyy")]
    [InlineData("id", "dd/mm/yyyy")]
    [InlineData("vi", "dd/mm/yyyy")]
    [InlineData("te", "dd/mm/yyyy")]
    [InlineData("gu", "dd/mm/yyyy")]
    [InlineData("pa", "dd/mm/yyyy")]
    [InlineData("sa", "dd/mm/yyyy")]
    [InlineData("ckb", "dd/mm/yyyy")]
    [InlineData("ms", "dd/mm/yyyy")]
    [InlineData("fil", "dd/mm/yyyy")]
    [InlineData("sw", "dd/mm/yyyy")]
    [InlineData("ta", "dd/mm/yyyy")]
    [InlineData("ml", "dd/mm/yyyy")]
    [InlineData("kn", "dd/mm/yyyy")]
    [InlineData("as", "dd/mm/yyyy")]
    [InlineData("or", "dd/mm/yyyy")]
    [InlineData("ur", "dd/mm/yyyy")]
    [InlineData("zh-Hans", "dd/mm/yyyy")]
    [InlineData("zh-Hant", "dd/mm/yyyy")]
    [InlineData("hi", "dd/mm/yyyy")]
    [InlineData("th", "dd/mm/yyyy")]
    [InlineData("ko", "dd/mm/yyyy")]
    public void LeDateSiRiportanoAllaFormaCanonica(string language, string localized) =>
        Assert.Equal("dd/mm/yyyy", _vocabulary.ToCanonical(localized, language));

    [Theory]
    [InlineData("it", "gg/mm/aaaa")]
    [InlineData("de", "tt/mm/jjjj")]
    [InlineData("fr", "jj/mm/aaaa")]
    [InlineData("ru", "дд/мм/гггг")]
    [InlineData("pl", "dd/mm/rrrr")]
    [InlineData("cs", "dd/mm/rrrr")]
    [InlineData("sk", "dd/mm/rrrr")]
    [InlineData("hu", "nn/hh/éééé")]
    [InlineData("el", "ηη/μμ/εεεε")]
    [InlineData("fi", "pp/kk/vvvv")]
    [InlineData("uk", "дд/мм/рррр")]
    public void LeDateSiRiscrivonoNellaLinguaDellUtente(string language, string expected) =>
        Assert.Equal(expected, _vocabulary.ToLanguage("dd/mm/yyyy", language));

    [Theory]
    [InlineData("it", "[ROSSO]0,00")]
    [InlineData("de", "[ROT]0,00")]
    [InlineData("fr", "[ROUGE]0,00")]
    [InlineData("ru", "[КРАСНЫЙ]0,00")]
    [InlineData("pl", "[CZERWONY]0,00")]
    [InlineData("cs", "[ČERVENÁ]0,00")]
    [InlineData("sk", "[ČERVENÁ]0,00")]
    [InlineData("hr", "[CRVENA]0,00")]
    [InlineData("sr-Latn", "[CRVENA]0,00")]
    [InlineData("sr-Cyrl", "[ЦРВЕНА]0,00")]
    [InlineData("hu", "[PIROS]0,00")]
    [InlineData("el", "[ΚΟΚΚΙΝΟ]0,00")]
    [InlineData("fi", "[PUNAINEN]0,00")]
    [InlineData("et", "[PUNANE]0,00")]
    [InlineData("lt", "[RAUDONA]0,00")]
    [InlineData("uk", "[ЧЕРВОНИЙ]0,00")]
    [InlineData("ja", "[赤]0.00")]
    [InlineData("ko", "[빨강]0.00")]
    [InlineData("th", "[สีแดง]0.00")]
    [InlineData("es", "[ROJO]0,00")]
    [InlineData("ca", "[VERMELL]0,00")]
    [InlineData("pt-PT", "[VERMELHO]0,00")]
    [InlineData("nl", "[ROOD]0,00")]
    [InlineData("sv", "[RÖD]0,00")]
    [InlineData("nb", "[RØD]0,00")]
    [InlineData("nn", "[RØD]0,00")]
    [InlineData("tr", "[KIRMIZI]0,00")]
    [InlineData("da", "[RØD]0,00")]
    [InlineData("zh-Hans", "[红色]0.00")]
    [InlineData("zh-Hant", "[紅色]0.00")]
    public void IColoriSiRiportanoAllaFormaCanonica(string language, string localized) =>
        Assert.StartsWith("[RED]", _vocabulary.ToCanonical(localized, language), StringComparison.Ordinal);

    [Theory]
    [InlineData("it", "NERO")]
    [InlineData("de", "SCHWARZ")]
    [InlineData("es", "NEGRO")]
    [InlineData("pt-PT", "PRETO")]
    [InlineData("nl", "ZWART")]
    [InlineData("sv", "SVART")]
    [InlineData("nb", "SVART")]
    [InlineData("nn", "SVART")]
    [InlineData("tr", "SİYAH")]
    [InlineData("da", "SORT")]
    [InlineData("fr", "NOIR")]
    [InlineData("ru", "ЧЕРНЫЙ")]
    [InlineData("pl", "CZARNY")]
    [InlineData("cs", "ČERNÁ")]
    [InlineData("sk", "ČIERNA")]
    [InlineData("hr", "CRNA")]
    [InlineData("sr-Latn", "CRNA")]
    [InlineData("sr-Cyrl", "ЦРНА")]
    [InlineData("hu", "FEKETE")]
    [InlineData("el", "ΜΑΥΡΟ")]
    [InlineData("fi", "MUSTA")]
    [InlineData("et", "MUST")]
    [InlineData("lt", "JUODA")]
    [InlineData("uk", "ЧОРНИЙ")]
    [InlineData("ja", "[黒]")]
    [InlineData("ko", "[검정]")]
    [InlineData("zh-Hans", "黑色")]
    [InlineData("zh-Hant", "黑色")]
    public void IColoriSiRiscrivonoNellaLinguaDellUtente(string language, string expected) =>
        Assert.Contains(expected, _vocabulary.ToLanguage("[BLACK]0.00", language), StringComparison.Ordinal);

    [Fact]
    public void IlTestoFraVirgoletteNonVieneTradotto()
    {
        var canonical = _vocabulary.ToCanonical("\"gennaio\" aaaa", "it");
        Assert.Contains("\"gennaio\"", canonical, StringComparison.Ordinal);
        Assert.EndsWith("yyyy", canonical, StringComparison.Ordinal);
    }

    [Fact]
    public void UnCarattereProtettoNonEUnSegnaposto()
    {
        var canonical = _vocabulary.ToCanonical(@"0\g", "it");
        Assert.EndsWith(@"\g", canonical, StringComparison.Ordinal);
    }

    [Fact]
    public void LeCondizioniNonSonoLingueEnonSiToccano() =>
        Assert.Contains("[>1000]", _vocabulary.ToCanonical("[>1000]0,00", "it"), StringComparison.Ordinal);

    [Fact]
    public void LaTraduzioneAndataERitornoRestituisceIlCodiceDiPartenza()
    {
        foreach (var language in _vocabulary.SupportedLanguages)
        {
            var localized = _vocabulary.ToLanguage("dd/mm/yyyy hh:mm", language);
            Assert.Equal("dd/mm/yyyy hh:mm", _vocabulary.ToCanonical(localized, language));
        }
    }

    [Fact]
    public void UnaLinguaSconosciutaRicadeSullInglese() =>
        Assert.Equal("dd/mm/yyyy", _vocabulary.ToCanonical("dd/mm/yyyy", "ja"));

    [Fact]
    public void UnCodiceLocalizzatoSiAnalizzaCorrettamente()
    {
        var format = new NumberFormatParser().Parse("[ROSSO]gg/mm/aaaa", "it", _vocabulary);

        Assert.Equal("Red", format.Sections[0].ColorName);
        Assert.Equal(FormatValueKind.DateTime, format.Sections[0].ValueKind);
    }
}

public sealed class FormatCodeKeywordTests
{
    [Theory]
    [InlineData("it")]
    [InlineData("de")]
    [InlineData("es")]
    [InlineData("fr")]
    public void GeneralKeywordSurvivesTranslation(string language)
    {
        var vocabulary = new PulseOffice.Sheets.Formatting.FormatCodeVocabulary();
        Assert.Equal("General", vocabulary.ToCanonical("General", language));
        Assert.Equal("General", vocabulary.ToCanonical("Standard", language));
        Assert.Equal(language == "es" ? "General" : "Standard", vocabulary.ToLanguage("General", language));
        Assert.True(new PulseOffice.Sheets.Formatting.NumberFormatParser().Parse("Standard", language, vocabulary).IsGeneral);
    }
}
