using PulseOffice.Formats.Odf;
using PulseOffice.Sheets.Addressing;
using Xunit;

namespace PulseOffice.Shell.Tests;

public sealed class Round362BudgetTemplateTests
{
    private static readonly string Root = Path.Combine(AppContext.BaseDirectory, "templates");

    [Theory]
    [InlineData("it", "€")]
    [InlineData("de", "€")]
    [InlineData("es", "€")]
    [InlineData("pt-PT", "€")]
    [InlineData("nl", "€")]
    [InlineData("sv", "kr")]
    [InlineData("nb", "kr")]
    [InlineData("nn", "kr")]
    [InlineData("tr", "₺")]
    [InlineData("da", "kr.")]
    [InlineData("fr", "€")]
    [InlineData("en", "£")]
    [InlineData("ar", "ج.م")]
    [InlineData("ru", "₽")]
    [InlineData("uk", "₴")]
    [InlineData("be", "Br")]
    [InlineData("ja", "¥")]
    [InlineData("zh-Hans", "¥")]
    [InlineData("zh-Hant", "NT$")]
    [InlineData("hi", "₹")]
    [InlineData("th", "฿")]
    [InlineData("pl", "zł")]
    [InlineData("cs", "Kč")]
    [InlineData("sk", "€")]
    [InlineData("hr", "€")]
    [InlineData("sr-Latn", "RSD")]
    [InlineData("bs", "KM")]
    [InlineData("sl", "€")]
    [InlineData("ca", "€")]
    [InlineData("eu", "€")]
    [InlineData("is", "kr.")]
    [InlineData("fo", "kr")]
    [InlineData("lb", "€")]
    [InlineData("sq", "Lekë")]
    [InlineData("mt", "€")]
    [InlineData("ga", "€")]
    [InlineData("cy", "£")]
    [InlineData("gd", "£")]
    [InlineData("br", "€")]
    [InlineData("az", "₼")]
    [InlineData("kk", "₸")]
    [InlineData("hy", "֏")]
    [InlineData("eo", "€")]
    [InlineData("ka", "₾")]
    [InlineData("bn", "₹")]
    [InlineData("mr", "₹")]
    [InlineData("ne", "रु")]
    [InlineData("id", "Rp")]
    [InlineData("vi", "₫")]
    [InlineData("te", "₹")]
    [InlineData("gu", "₹")]
    [InlineData("pa", "₹")]
    [InlineData("sa", "₹")]
    [InlineData("ckb", "د.ع.")]
    [InlineData("ms", "RM")]
    [InlineData("fil", "₱")]
    [InlineData("sw", "Ksh")]
    [InlineData("ta", "₹")]
    [InlineData("ml", "₹")]
    [InlineData("kn", "₹")]
    [InlineData("as", "₹")]
    [InlineData("or", "₹")]
    [InlineData("sr-Cyrl", "RSD")]
    [InlineData("ro", "lei")]
    [InlineData("hu", "Ft")]
    [InlineData("el", "€")]
    [InlineData("bg", "€")]
    [InlineData("mk", "ден.")]
    [InlineData("gl", "€")]
    [InlineData("af", "R")]
    [InlineData("fi", "€")]
    [InlineData("et", "€")]
    [InlineData("lt", "€")]
    [InlineData("lv", "€")]
    [InlineData("ko", "₩")]
    [InlineData("he", "₪")]
    [InlineData("fa", "ریال")]
    [InlineData("ur", "Rs")]
    public void The_budget_names_its_font_shows_the_local_currency_and_colours_an_overspend(string language, string currency)
    {
        var path = Directory.EnumerateFiles(Path.Combine(Root, language), "*.fods").Single();
        using var stream = File.OpenRead(path);
        var workbook = new OdsSpreadsheetReader().Read(stream).Value!;
        var sheet = workbook.Sheets[0];
        string CodeAt(int row, int column) => workbook.NumberFormats.CodeOf(workbook.Styles.Get(sheet.StyleIdAt(new CellAddress(row, column))).NumberFormatId);

        Assert.All(new[] { new CellAddress(0, 0), new CellAddress(3, 0), new CellAddress(3, 1) },
            address => Assert.Equal("Liberation Sans", workbook.Styles.Get(sheet.StyleIdAt(address)).Font.Family));
        Assert.Contains(currency, CodeAt(3, 1), StringComparison.Ordinal);
        Assert.Contains("[RED]", CodeAt(3, 3), StringComparison.OrdinalIgnoreCase);
        Assert.Contains("[RED]", CodeAt(9, 3), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("[RED]", CodeAt(3, 1), StringComparison.OrdinalIgnoreCase);
    }
}
