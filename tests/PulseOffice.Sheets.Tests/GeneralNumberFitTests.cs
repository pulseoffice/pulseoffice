using System.Globalization;
using PulseOffice.Sheets.Formatting;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.Tests;

public sealed class GeneralNumberFitTests
{
    private static readonly NumberFormatter Formatter =
        new(CultureInfo.InvariantCulture, serial => DateTime.FromOADate(serial));

    [Theory]
    [InlineData(1.0 / 3, 8, "0.333333")]
    [InlineData(1.0 / 3, 4, "0.33")]
    [InlineData(0.123456789012, 6, "0.1235")]
    [InlineData(1234.5678, 6, "1234.6")]
    [InlineData(1234.5678, 4, "1235")]
    [InlineData(123456789, 6, "1E+08")]
    [InlineData(-0.000001234, 9, "-1.23E-06")]
    [InlineData(12345678901234567, 15, "1.23457E+16")]
    public void General_rounds_to_the_room_of_the_column(double number, double characters, string shown)
    {
        var text = Formatter.Format(CellValue.Number(number), NumberFormat.General, characters).Text;
        Assert.Equal(shown, text);
        Assert.True(text.Length <= Math.Max(characters, 7));
    }
}
