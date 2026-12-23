using System.Globalization;
using PulseOffice.Sheets.Formatting;
using Xunit;

namespace PulseOffice.Sheets.Tests;

public sealed class Round390NegativeCurrencyTests
{
    private readonly CellInputRecognizer _recognizer = new(new FixedSpreadsheetLocale(CultureInfo.GetCultureInfo("it-IT")));

    [Theory]
    [InlineData("-€ 5,00", -5)]
    [InlineData("(€ 5,00)", -5)]
    [InlineData("€ -5,00", -5)]
    [InlineData("-5,00 €", -5)]
    [InlineData("(5,00 €)", -5)]
    [InlineData("+€ 1.234,50", 1234.5)]
    public void Signs_and_parentheses_around_the_symbol_give_negative_currency(string typed, double expected)
    {
        var recognized = _recognizer.Recognize(typed);

        Assert.Equal(expected, recognized.Value.AsNumber(), 9);
        Assert.NotNull(recognized.FormatCode);
    }

    [Theory]
    [InlineData("-(€ 5,00)")]
    [InlineData("(€ -5,00)")]
    public void A_doubled_sign_stays_text(string typed) =>
        Assert.Equal(PulseOffice.Sheets.Values.ValueKind.Text, _recognizer.Recognize(typed).Value.Kind);
}
