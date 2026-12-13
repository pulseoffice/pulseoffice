using System.Globalization;
using PulseOffice.Sheets.Formatting;
using Xunit;

namespace PulseOffice.Sheets.Tests;

public sealed class LocalFormatCodeTests
{
    private static LocalFormatCode For(string culture) =>
        new(new FixedSpreadsheetLocale(CultureInfo.GetCultureInfo(culture)), new FormatCodeVocabulary());

    [Theory]
    [InlineData("it-IT", "#,##0.00", "#.##0,00")]
    [InlineData("it-IT", "dd/mm/yyyy", "gg/mm/aaaa")]
    [InlineData("it-IT", "General", "Standard")]
    [InlineData("it-IT", "0.00 \"a.b\";[RED]-0.00", "0,00 \"a.b\";[ROSSO]-0,00")]
    [InlineData("de-DE", "dd.mm.yyyy", "tt.mm.jjjj")]
    [InlineData("de-DE", "0,,", "0..")]
    [InlineData("en-US", "#,##0.00", "#,##0.00")]
    [InlineData("en-US", "General", "General")]
    [InlineData("fr-FR", "#,##0.00", "#\u202F##0,00")]
    [InlineData("fr-FR", "# ?/?", "# ?/?")]
    [InlineData("fr-FR", "00 00", "00\\ 00")]
    public void The_code_is_shown_in_the_notation_of_the_language(string culture, string canonical, string shown) =>
        Assert.Equal(shown, For(culture).Shown(canonical));

    [Fact]
    public void A_typed_space_groups_digits_in_french() => Assert.Equal("#,##0.00", For("fr-FR").Canonical("# ##0,00"));

    [Theory]
    [InlineData("it-IT")]
    [InlineData("de-DE")]
    [InlineData("es-ES")]
    [InlineData("fr-FR")]
    [InlineData("en-US")]
    public void What_is_shown_reads_back_as_the_same_code(string culture)
    {
        var codes = For(culture);
        foreach (var code in new[] { "General", "#,##0.00", "0.00%", "0.00E+00", "dd/mm/yyyy", "hh:mm:ss", "# ?/?", "#,##0.00 \"€\";[RED]-#,##0.00 \"€\"", "0,,", "@" })
            Assert.Equal(code, codes.Canonical(codes.Shown(code)));
    }
}
