using System.Globalization;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Formatting;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.Engine.Tests;

public sealed class Round342EntryRecognitionTests
{
    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 6, 15, 12, 0, 0, TimeSpan.Zero);

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }

    private static CellInputRecognizer For(string culture) =>
        new(new FixedSpreadsheetLocale(CultureInfo.GetCultureInfo(culture)), new SystemDateCode(), new AmbientDateEpoch(), new FixedClock());

    [Theory]
    [InlineData("it-IT", "1/2")]
    [InlineData("en-US", "2/1")]
    [InlineData("en-US", "1-Feb")]
    [InlineData("it-IT", "1 febbraio")]
    public void Day_and_month_without_year_is_a_date_of_the_current_year(string culture, string typed)
    {
        var input = For(culture).Recognize(typed);

        Assert.Equal(ValueKind.Number, input.Value.Kind);
        Assert.Equal(culture.StartsWith("en", StringComparison.Ordinal) ? "d-mmm" : "dd-mmm", input.FormatCode);
        Assert.Equal(new DateTime(2026, 2, 1), DateTime.FromOADate(input.Value.AsNumber()));
    }

    [Fact]
    public void Exponent_input_takes_the_scientific_format()
    {
        var input = For("en-US").Recognize("1e3");

        Assert.Equal(1000, input.Value.AsNumber());
        Assert.Equal("0.00E+00", input.FormatCode);
    }

    [Theory]
    [InlineData("en-US", "$10", "\"$\"#,##0.00")]
    [InlineData("it-IT", "10 €", "#,##0.00 \"€\"")]
    public void Currency_code_follows_the_culture_placement(string culture, string typed, string expected) =>
        Assert.Equal(expected, For(culture).Recognize(typed).FormatCode);
}
