using System.Globalization;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Formatting;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.Engine.Tests;

public sealed class Round346EntryRecognitionTests
{
    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 6, 15, 12, 0, 0, TimeSpan.Zero);

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }

    private static RecognizedInput Recognize(string culture, string typed) =>
        new CellInputRecognizer(new FixedSpreadsheetLocale(CultureInfo.GetCultureInfo(culture)), new SystemDateCode(), new AmbientDateEpoch(), new FixedClock())
            .Recognize(typed);

    [Fact]
    public void A_plain_space_groups_digits_in_French() =>
        Assert.Equal(1234.5, Recognize("fr-FR", "1 234,5").Value.AsNumber());

    [Theory]
    [InlineData("de-DE", "15.3.")]
    [InlineData("de-DE", "15.3")]
    public void German_day_and_month_with_dots_is_a_date(string culture, string typed)
    {
        var input = Recognize(culture, typed);

        Assert.Equal(new DateTime(2026, 3, 15), DateTime.FromOADate(input.Value.AsNumber()));
        Assert.Equal("dd\\. mmm", input.FormatCode);
    }

    [Theory]
    [InlineData("en-US", "#N/A", CellError.NotAvailable)]
    [InlineData("de-DE", "#NV", CellError.NotAvailable)]
    [InlineData("fr-FR", "#VALEUR!", CellError.Value)]
    [InlineData("de-DE", "#DIV/0!", CellError.DivideByZero)]
    public void A_typed_error_literal_is_that_error(string culture, string typed, CellError expected) =>
        Assert.Equal(CellValue.FromError(expected), Recognize(culture, typed).Value);

    [Fact]
    public void Errors_and_booleans_are_shown_in_the_interface_language_and_centred()
    {
        var formatter = new NumberFormatter(CultureInfo.GetCultureInfo("de-DE"), DateTime.FromOADate);
        var shown = formatter.Format(CellValue.FromError(CellError.Value), NumberFormat.General);

        Assert.Equal("#WERT!", shown.Text);
        Assert.True(shown.CentredInGeneral);
        Assert.True(formatter.Format(CellValue.Boolean(false), NumberFormat.General).CentredInGeneral);
    }
}
