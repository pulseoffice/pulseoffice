using System.Globalization;
using PulseOffice.Sheets.Engine.Evaluation.Functions;
using PulseOffice.Sheets.Formatting;
using Xunit;

namespace PulseOffice.Sheets.Engine.Tests;

public sealed class Round346TextFormatTests
{
    private static string Canonical(string culture, string format)
    {
        var locale = new FixedSpreadsheetLocale(CultureInfo.GetCultureInfo(culture));
        return new LocalizedFormatTokens(locale, new LocalFormatSeparators(locale)).ToCanonical(format);
    }

    [Theory]
    [InlineData("de-DE", "#.##0,00", "#,##0.00")]
    [InlineData("fr-FR", "# ##0,00", "#,##0.00")]
    [InlineData("en-US", "#,##0.00", "#,##0.00")]
    [InlineData("de-DE", "TT.MM.JJJJ", "dd.mm.yyyy")]
    public void TEXT_reads_its_format_with_the_separators_of_the_interface_language(string culture, string format, string expected) =>
        Assert.Equal(expected, Canonical(culture, format));
}
