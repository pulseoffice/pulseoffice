using System.Globalization;
using PulseOffice.Sheets.Formatting;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.Tests;

public sealed class LanguageLettersInCellsTests
{
    private readonly CellInputRecognizer _input = new();
    private readonly FormatCodeVocabulary _codes = new();
    private readonly NumberFormatParser _parser = new();

    public static TheoryData<string> Languages => [.. SpreadsheetVocabulary.Shared.Languages];

    private static string Shown(double number, NumberFormat format, string culture) =>
        new NumberFormatter(CultureInfo.GetCultureInfo(culture), DateTime.FromOADate).Format(CellValue.Number(number), format).Text;

    [Theory]
    [InlineData("tr-TR", "yanlış", false)]
    [InlineData("tr-TR", "doğru", true)]
    [InlineData("tr-TR", "false", false)]
    [InlineData("it-IT", "falso", false)]
    [InlineData("de-DE", "falsch", false)]
    public void Logical_words_are_read_in_lower_case(string culture, string typed, bool expected) =>
        Assert.Equal(CellValue.Boolean(expected), _input.Recognize(typed, CultureInfo.GetCultureInfo(culture)).Value);

    [Theory]
    [InlineData("tr-TR", "#sayı!", CellError.Number)]
    [InlineData("tr-TR", "#SAYI/0!", CellError.DivideByZero)]
    [InlineData("tr-TR", "#div/0!", CellError.DivideByZero)]
    [InlineData("el-GR", "#τιμή!", CellError.Value)]
    [InlineData("el-GR", "#τιμη!", CellError.Value)]
    [InlineData("it-IT", "#rif!", CellError.Reference)]
    public void Error_words_are_read_in_lower_case(string culture, string typed, CellError expected) =>
        Assert.Equal(CellValue.FromError(expected), _input.Recognize(typed, CultureInfo.GetCultureInfo(culture)).Value);

    [Theory]
    [MemberData(nameof(Languages))]
    public void General_crosses_every_language_inside_a_longer_code(string language)
    {
        const string code = "General;[RED]-General;\"-\"";
        var local = _codes.ToLanguage(code, language);

        Assert.StartsWith(SpreadsheetVocabulary.Shared.For(language).General + ";", local, StringComparison.Ordinal);
        Assert.Equal(code, _codes.ToCanonical(local, language));
    }

    [Fact]
    public void A_general_section_shows_the_number()
    {
        var format = _parser.Parse("General\" kg\";[RED]-General");

        Assert.Equal("2,5 kg", Shown(2.5, format, "it-IT"));
        Assert.Equal("-2,5", Shown(-2.5, format, "it-IT"));
        Assert.Equal("Red", format.Sections[1].ColorName);
    }

    [Theory]
    [InlineData("tr-TR", "%50", 0.5, "%0", "%50")]
    [InlineData("tr-TR", "-%12,5", -0.125, "%0.00", "-%12,50")]
    [InlineData("tr-TR", "50%", 0.5, "0%", "50%")]
    [InlineData("it-IT", "50%", 0.5, "0%", "50%")]
    [InlineData("eu-ES", "% 50", 0.5, "%0", "%50")]
    public void A_percentage_is_shown_as_it_was_typed(string culture, string typed, double value, string code, string shown)
    {
        var read = _input.Recognize(typed, CultureInfo.GetCultureInfo(culture));

        Assert.Equal((CellValue.Number(value), code), (read.Value, read.FormatCode));
        Assert.Equal(shown, Shown(value, _parser.Parse(code), culture));
        Assert.Equal(value, _input.Recognize(shown, CultureInfo.GetCultureInfo(culture)).Value.AsNumber());
    }

    [Fact]
    public void A_percent_sign_before_the_number_stays_text_elsewhere() =>
        Assert.Equal(CellValue.Text("%50"), _input.Recognize("%50", CultureInfo.GetCultureInfo("it-IT")).Value);
}
