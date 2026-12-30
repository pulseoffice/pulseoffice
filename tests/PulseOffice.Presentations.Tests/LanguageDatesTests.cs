using System.Globalization;
using PulseOffice.Foundation.Text;
using PulseOffice.Presentations;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Presentations.Tests;

public sealed class LanguageDatesTests
{
    private static readonly DateTime Moment = new(2027, 3, 1);
    private readonly TextCultures _cultures = new(CultureInfo.InvariantCulture);
    private readonly HeaderFooterDateFormats _formats = new();
    private readonly LanguageDatePatterns _patterns = new();

    [Theory]
    [InlineData("en-US", "March 1, 2027", "March 27")]
    [InlineData("it-IT", "1 marzo 2027", "marzo 27")]
    [InlineData("es-ES", "1 de marzo de 2027", "marzo de 27")]
    [InlineData("ca-ES", "1 de març del 2027", "març del 27")]
    [InlineData("hu-HU", "2027. március 1.", "27. március")]
    [InlineData("lt-LT", "2027 m. kovo 1 d.", "27 m. kovas")]
    [InlineData("cs-CZ", "1. března 2027", "březen 27")]
    [InlineData("ja-JP", "2027年3月1日", "27年3月")]
    [InlineData("eo-001", "1-a de Marto 2027", "Marto 27")]
    [InlineData("hy-AM", "1 մարտի, 2027 թ.", "27 թ․ մարտ")]
    [InlineData("th-TH", "1 มีนาคม 2027", "มีนาคม 27")]
    [InlineData("fa-IR", "1 مارس 2027", "27 مارس")]
    public void Dates_of_the_slides_follow_the_language(string language, string day, string month)
    {
        var culture = _cultures.For(language);

        Assert.Equal(day, _formats.Render(HeaderFooterDateFormat.DayMonthYear, Moment, culture));
        Assert.Equal(month, _formats.Render(HeaderFooterDateFormat.MonthShortYear, Moment, culture));
    }

    [Fact]
    public void Every_language_has_a_date_with_day_month_and_year()
    {
        foreach (var language in PulseOffice.Foundation.Languages.LanguageTable.Shared.All)
        {
            var culture = _cultures.For(language.Region);
            var written = _patterns.Render(new DateTime(2027, 3, 17), _patterns.DayMonthYear(culture), culture);

            Assert.True(written.Contains("2027", StringComparison.Ordinal) && written.Contains("17", StringComparison.Ordinal), $"{language.Tag}: {written}");
        }
    }

    [Fact]
    public void A_date_field_of_a_slide_follows_the_language() =>
        Assert.Equal("1 de marzo de 2027", new FieldClockFormatter().Format(TextFieldKind.Date, Moment, new DateFieldFormats().PatternOf("datetime3"), _cultures.For("es-ES")));

    [Fact]
    public void A_pattern_stored_in_a_document_stays_as_it_is() =>
        Assert.Equal("1 marzo 2027", new FieldClockFormatter().Format(TextFieldKind.Date, Moment, "d MMMM yyyy", _cultures.For("es-ES")));
}
