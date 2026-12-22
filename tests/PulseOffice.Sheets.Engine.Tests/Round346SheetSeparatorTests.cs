using PulseOffice.Sheets.Engine.Localization;
using PulseOffice.Sheets.Engine.Parsing;
using Xunit;

namespace PulseOffice.Sheets.Engine.Tests;

public sealed class Round346SheetSeparatorTests
{
    private readonly FormulaLocalization _localization = new(new FormulaParser(), new FunctionNameVocabulary());

    [Theory]
    [InlineData("en", "=SUM($Sheet1.$B$2:$B$6)", "=SUM($Sheet1!$B$2:$B$6)")]
    [InlineData("en", "='My Sheet'.A1+Sheet2.A:A", "='My Sheet'!A1+Sheet2!A:A")]
    [InlineData("en", "=F.DIST(1;2;1)+Rate.ABC", "=F.DIST(1,2,1)+Rate.ABC")]
    [InlineData("de", "=SUM(Sheet1.B2)", "=SUMME(Sheet1.B2)")]
    public void English_shows_the_sheet_separator_of_Excel(string language, string canonical, string shown) =>
        Assert.Equal(shown, _localization.ToDisplay(canonical, language));
}
