using System.Globalization;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Formatting;
using Xunit;

namespace PulseOffice.Sheets.Engine.Tests;

public sealed class Round358EditTextDigitsTests
{
    [Theory]
    [InlineData(1761231.9099999997, "1761231,91")]
    [InlineData(0.1 + 0.2, "0,3")]
    [InlineData(1.5, "1,5")]
    public void The_formula_bar_shows_at_most_fifteen_significant_digits(double number, string expected)
    {
        var texts = new CellEditText(new FixedSpreadsheetLocale(CultureInfo.GetCultureInfo("it-IT")), new NumberFormatParser());

        Assert.Equal(expected, texts.Number(number, string.Empty));
    }
}
