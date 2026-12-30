using System.Globalization;
using PulseOffice.Foundation.Languages;
using PulseOffice.Foundation.Text;
using PulseOffice.Sheets.Engine.Evaluation.Functions;
using PulseOffice.Sheets.Engine.Localization;
using PulseOffice.Sheets.Engine.Parsing;
using PulseOffice.Sheets.Formatting;
using Xunit;

namespace PulseOffice.Sheets.Engine.Tests;

public sealed class InterfaceLanguageConventionTests
{
    private readonly FormulaLocalization _formulas = new(new FormulaParser(), new FunctionNameVocabulary());

    [Theory]
    [InlineData("pl", "=SUMA(1,5;2)")]
    [InlineData("cs", "=SUMA(1,5;2)")]
    [InlineData("sk", "=SUM(1,5;2)")]
    [InlineData("hr", "=SUM(1,5;2)")]
    [InlineData("ro", "=SUM(1,5;2)")]
    [InlineData("el", "=SUM(1,5;2)")]
    [InlineData("pt-BR", "=SOMA(1,5;2)")]
    [InlineData("pt-PT", "=SOMA(1,5;2)")]
    [InlineData("nl", "=SOM(1,5;2)")]
    [InlineData("sv", "=SUMMA(1,5;2)")]
    [InlineData("tr", "=TOPLA(1,5;2)")]
    [InlineData("hu", "=SZUM(1,5;2)")]
    [InlineData("bg", "=SUM(1,5;2)")]
    [InlineData("mk", "=SUM(1,5;2)")]
    [InlineData("gl", "=SUMA(1,5;2)")]
    [InlineData("af", "=SUM(1,5;2)")]
    [InlineData("fi", "=SUMMA(1,5;2)")]
    [InlineData("et", "=SUM(1,5;2)")]
    [InlineData("lt", "=SUM(1,5;2)")]
    [InlineData("lv", "=SUM(1,5;2)")]
    [InlineData("ru", "=СУММ(1,5;2)")]
    [InlineData("uk", "=SUM(1,5;2)")]
    [InlineData("be", "=SUM(1,5;2)")]
    [InlineData("nb", "=SUMMER(1,5;2)")]
    [InlineData("nn", "=SUMMER(1,5;2)")]
    [InlineData("sr-Latn", "=SUM(1,5;2)")]
    [InlineData("bs", "=SUM(1,5;2)")]
    [InlineData("sl", "=SUM(1,5;2)")]
    [InlineData("ca", "=SUMA(1,5;2)")]
    [InlineData("eu", "=BATU(1,5;2)")]
    [InlineData("is", "=SUM(1,5;2)")]
    [InlineData("fo", "=SUM(1,5;2)")]
    [InlineData("lb", "=SUM(1,5;2)")]
    [InlineData("sq", "=SUM(1,5;2)")]
    [InlineData("ga", "=SUM(1.5,2)")]
    [InlineData("cy", "=SUM(1.5,2)")]
    [InlineData("br", "=SUM(1,5;2)")]
    [InlineData("az", "=SUM(1,5;2)")]
    [InlineData("eo", "=SUM(1,5;2)")]
    [InlineData("id", "=SUM(1,5;2)")]
    [InlineData("vi", "=SUM(1,5;2)")]
    [InlineData("ms", "=SUM(1.5,2)")]
    [InlineData("fil", "=SUM(1.5,2)")]
    [InlineData("sw", "=SUM(1.5,2)")]
    [InlineData("hy", "=SUM(1,5;2)")]
    [InlineData("ka", "=SUM(1,5;2)")]
    [InlineData("bn", "=SUM(1.5,2)")]
    [InlineData("te", "=SUM(1.5,2)")]
    [InlineData("mr", "=SUM(1.5,2)")]
    [InlineData("ta", "=SUM(1.5,2)")]
    [InlineData("gu", "=SUM(1.5,2)")]
    [InlineData("pa", "=SUM(1.5,2)")]
    [InlineData("ne", "=SUM(1.5,2)")]
    [InlineData("ml", "=SUM(1.5,2)")]
    [InlineData("kn", "=SUM(1.5,2)")]
    [InlineData("as", "=SUM(1.5,2)")]
    [InlineData("or", "=SUM(1.5,2)")]
    [InlineData("sa", "=SUM(1.5,2)")]
    [InlineData("sr-Cyrl", "=SUM(1,5;2)")]
    [InlineData("ja", "=SUM(1.5,2)")]
    [InlineData("mt", "=SUM(1.5,2)")]
    [InlineData("gd", "=SUM(1.5,2)")]
    [InlineData("kk", "=SUM(1,5;2)")]
    [InlineData("ko", "=SUM(1.5,2)")]
    [InlineData("zh-Hans", "=SUM(1.5,2)")]
    [InlineData("zh-Hant", "=SUM(1.5,2)")]
    [InlineData("ar", "=SUM(1.5,2)")]
    [InlineData("he", "=SUM(1.5,2)")]
    [InlineData("fa", "=SUM(1.5,2)")]
    [InlineData("ur", "=SUM(1.5,2)")]
    [InlineData("ckb", "=SUM(1.5,2)")]
    [InlineData("hi", "=SUM(1.5,2)")]
    [InlineData("th", "=SUM(1.5,2)")]
    [InlineData("it", "=SOMMA(1,5;2)")]
    [InlineData("de", "=SUMME(1,5;2)")]
    [InlineData("en", "=SUM(1.5,2)")]
    public void Formulas_follow_the_decimal_separator_of_the_language(string language, string shown)
    {
        Assert.Equal(shown, _formulas.ToDisplay("=SUM(1.5;2)", language));
        Assert.Equal("=SUM(1.5;2)", _formulas.ToCanonical(shown, language));
    }

    [Fact]
    public void Every_language_translates_a_formula_and_back()
    {
        const string canonical = "=IF(TRUE;CEILING(A1;1.5);SUM({1;2|3;4}))";

        Assert.All(LanguageTable.Shared.All, language => Assert.Equal(canonical, _formulas.ToCanonical(_formulas.ToDisplay(canonical, language.Tag), language.Tag)));
    }

    [Fact]
    public void Descriptions_and_argument_names_fall_back_to_English()
    {
        var descriptions = new FunctionDescriptions();

        Assert.Equal(descriptions.Describe("SUM", "en"), descriptions.Describe("SUM", "tlh"));
        Assert.NotEqual(descriptions.Describe("SUM", "en"), descriptions.Describe("SUM", "it"));
        Assert.Equal("number1", new FunctionArgumentNames().Localize("number1", "tlh"));
    }

    [Theory]
    [InlineData("hr-HR", "24. 12. 2026.")]
    [InlineData("hr-HR", "24.12.2026")]
    [InlineData("hu-HU", "2026. 12. 24.")]
    [InlineData("ja-JP", "2026/12/24")]
    [InlineData("ja-JP", "26/12/24")]
    [InlineData("fa-IR", "2026/12/24")]
    [InlineData("ur-PK", "24/12/2026")]
    [InlineData("ckb-IQ", "2026-12-24")]
    [InlineData("th-TH", "24/12/2026")]
    [InlineData("ar-EG", "24/12/2026")]
    [InlineData("sv-SE", "2026-12-24")]
    [InlineData("pl-PL", "24.12.2026")]
    public void Typed_dates_are_Gregorian_in_every_language(string culture, string typed)
    {
        var recognized = new CellInputRecognizer(new FixedSpreadsheetLocale(new PlainCultures().Of(CultureInfo.GetCultureInfo(culture)))).Recognize(typed);

        Assert.Equal((new DateTime(2026, 12, 24) - new DateTime(1899, 12, 30)).TotalDays, recognized.Value.AsNumber());
    }

    [Theory]
    [InlineData("hi-IN", "12,34,567.5", 1234567.5)]
    [InlineData("bn-IN", "12,34,567.5", 1234567.5)]
    [InlineData("te-IN", "12,34,567.5", 1234567.5)]
    [InlineData("mr-IN", "12,34,567.5", 1234567.5)]
    [InlineData("ta-IN", "12,34,567.5", 1234567.5)]
    [InlineData("ne-NP", "12,34,567.5", 1234567.5)]
    [InlineData("ml-IN", "12,34,567.5", 1234567.5)]
    [InlineData("kn-IN", "1,234,567.5", 1234567.5)]
    [InlineData("as-IN", "12,34,567.5", 1234567.5)]
    [InlineData("or-IN", "12,34,567.5", 1234567.5)]
    [InlineData("sa-IN", "12,34,567.5", 1234567.5)]
    [InlineData("hi-IN", "1,234,567", 1234567)]
    [InlineData("fa-IR", "-1,234.5", -1234.5)]
    [InlineData("ur-PK", "-1,234,567.5", -1234567.5)]
    [InlineData("ckb-IQ", "-1,234.5", -1234.5)]
    [InlineData("sv-SE", "-1234,5", -1234.5)]
    [InlineData("pl-PL", "1 234,5", 1234.5)]
    public void Typed_numbers_use_Latin_digits_in_every_language(string culture, string typed, double expected) =>
        Assert.Equal(expected, new CellInputRecognizer(new FixedSpreadsheetLocale(new PlainCultures().Of(CultureInfo.GetCultureInfo(culture)))).Recognize(typed).Value.AsNumber());
}
