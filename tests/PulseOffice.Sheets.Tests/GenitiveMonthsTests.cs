using System.Globalization;
using PulseOffice.Sheets.Formatting;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.Tests;

public sealed class GenitiveMonthsTests
{
    [Theory]
    [InlineData("ru-RU", "d mmmm yyyy", "1 марта 2027")]
    [InlineData("ru-RU", "mmmm yyyy", "март 2027")]
    [InlineData("pl-PL", "dddd, d mmmm", "poniedziałek, 1 marca")]
    [InlineData("pl-PL", "dddd mmmm", "poniedziałek marzec")]
    [InlineData("it-IT", "d mmmm yyyy", "1 marzo 2027")]
    public void A_month_beside_its_day_takes_the_genitive(string language, string format, string expected) =>
        Assert.Equal(expected, new NumberFormatter(CultureInfo.GetCultureInfo(language), DateTime.FromOADate)
            .Format(CellValue.Number(new DateTime(2027, 3, 1).ToOADate()), new NumberFormatParser().Parse(format)).Text);
}
