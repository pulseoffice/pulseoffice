using System.Globalization;
using PulseOffice.Sheets.Formatting;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.Tests;

public sealed class Round366ConditionalSignTests
{
    private static string Format(double value, string code) =>
        new NumberFormatter(CultureInfo.InvariantCulture, serial => new DateTime(1899, 12, 30).AddDays(serial))
            .Format(CellValue.Number(value), new NumberFormatParser().Parse(code)).Text;

    [Theory]
    [InlineData(-17.5, "-17.50")]
    [InlineData(36.2, "+36.20")]
    [InlineData(0, "-0.00")]
    public void A_section_after_a_positive_condition_shows_the_magnitude(double value, string expected) =>
        Assert.Equal(expected, Format(value, "[>0]\"+\"0.00;\"-\"0.00"));

    [Fact]
    public void A_section_after_another_condition_keeps_the_sign() =>
        Assert.Equal("-5", Format(-5, "[>100]\"big\";0"));

    [Fact]
    public void Positive_negative_and_zero_sections_print_zero_without_sign() =>
        Assert.Equal("0.00", Format(0, "\"+\"0.00;\"-\"0.00;0.00"));
}
