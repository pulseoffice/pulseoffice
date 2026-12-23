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
    [InlineData("fr", "€")]
    [InlineData("en", "£")]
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
