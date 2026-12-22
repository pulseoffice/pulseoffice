using System.Globalization;
using PulseOffice.Sheets.Formatting;
using Xunit;

namespace PulseOffice.Sheets.Tests;

public sealed class Round342LocaleFormatCodesTests
{
    private static LocaleFormatCodes For(string culture) =>
        new(new FixedSpreadsheetLocale(CultureInfo.GetCultureInfo(culture)), new SystemDateCode());

    [Theory]
    [InlineData("en-US", "\"$\"#,##0.00", "m/d/yyyy")]
    [InlineData("de-DE", "#,##0.00 \"€\"", "dd.mm.yyyy")]
    [InlineData("it-IT", "#,##0.00 \"€\"", "dd/mm/yyyy")]
    public void Currency_and_short_date_follow_the_spreadsheet_locale(string culture, string currency, string date)
    {
        var codes = For(culture);

        Assert.Equal(currency, codes.Currency());
        Assert.Equal(date, codes.ShortDate());
    }

    [Fact]
    public void Date_results_take_the_locale_short_date()
    {
        var hints = new FormatHints(new FormatKindClassifier(), For("en-US"));
        var formats = new NumberFormatCatalog();

        var id = hints.Resolve(new FormatHint(FormatKind.Date, 0), formats);

        Assert.Equal("m/d/yyyy", formats.CodeOf(id));
    }
}
