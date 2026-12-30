using System.Globalization;
using PulseOffice.Foundation.Text;
using PulseOffice.Sheets.Formatting;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.Tests;

public sealed class RegionalEntryTests
{
    private readonly CellInputRecognizer _input = new();
    private readonly NumberFormatParser _parser = new();

    private static CultureInfo Plain(string name) => new PlainCultures().Of(CultureInfo.GetCultureInfo(name));

    [Theory]
    [InlineData("kn-IN")]
    [InlineData("hi-IN")]
    [InlineData("or-IN")]
    [InlineData("ml-IN")]
    [InlineData("en-IN")]
    public void Indian_regions_read_both_groupings(string culture)
    {
        Assert.Equal(CellValue.Number(1234567.5), _input.Recognize("12,34,567.5", Plain(culture)).Value);
        Assert.Equal(CellValue.Number(1234567.5), _input.Recognize("1,234,567.5", Plain(culture)).Value);
        Assert.Equal(ValueKind.Text, _input.Recognize("12,34,56", Plain(culture)).Value.Kind);
        Assert.Equal(ValueKind.Text, _input.Recognize("123,45,678", Plain(culture)).Value.Kind);
    }

    [Fact]
    public void Other_regions_keep_groups_of_three() =>
        Assert.Equal(ValueKind.Text, _input.Recognize("12,34,567", CultureInfo.GetCultureInfo("en-US")).Value.Kind);

    [Theory]
    [InlineData("or-IN")]
    [InlineData("mr-IN")]
    [InlineData("ml-IN")]
    public void Currencies_are_grouped_as_numbers(string culture) =>
        Assert.Equal([3, 2], Plain(culture).NumberFormat.CurrencyGroupSizes);

    [Fact]
    public void Odia_writes_and_reads_the_day_first()
    {
        var odia = Plain("or-IN");
        var typed = _input.Recognize("5/3/2027", odia);

        Assert.Equal("d/M/yyyy", odia.DateTimeFormat.ShortDatePattern);
        Assert.Equal(CellValue.Number(new DateTime(2027, 3, 5).ToOADate()), typed.Value);
        Assert.Equal("d/m/yyyy", typed.FormatCode);
        Assert.Equal("5/3/2027", new NumberFormatter(odia, DateTime.FromOADate).Format(typed.Value, _parser.Parse(typed.FormatCode!)).Text);
    }

    [Theory]
    [InlineData("tr-TR", "%0.00", "%50,00", "%0.0")]
    [InlineData("eu-ES", "%0.00", "%50,00", "%0.0")]
    [InlineData("it-IT", "0.00%", "50,00%", "0.0%")]
    public void The_percent_format_writes_the_sign_where_the_language_does(string culture, string code, string shown, string fewer)
    {
        var locale = new FixedSpreadsheetLocale(CultureInfo.GetCultureInfo(culture));
        var designer = new NumberFormatDesigner(locale);
        var chosen = designer.Recognize(code);

        Assert.Equal(code, new LocaleFormatCodes(locale, new SystemDateCode()).Percent());
        Assert.Equal(shown, new NumberFormatter(locale.Culture, DateTime.FromOADate).Format(CellValue.Number(0.5), _parser.Parse(code)).Text);
        Assert.Equal((NumberCategory.Percent, 2), (chosen.Category, chosen.Decimals));
        Assert.Equal(code, designer.Compose(new NumberFormatChoice { Category = NumberCategory.Percent, Decimals = 2 }));
        Assert.Equal(fewer, new NumberFormatDesigner().Compose(chosen with { Decimals = 1 }));
    }
}
