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
    [InlineData("de", "=SUM(Sheet1.B2)", "=SUMME(Sheet1!B2)")]
    [InlineData("it", "=SUM('Foglio 1'.B2:C3;Foglio2.A1*2.5)", "=SOMMA('Foglio 1'!B2:C3;Foglio2!A1*2,5)")]
    [InlineData("hi", "=Sheet2.A1*2", "=Sheet2!A1*2")]
    public void Every_language_shows_the_sheet_separator_of_Excel(string language, string canonical, string shown) =>
        Assert.Equal(shown, _localization.ToDisplay(canonical, language));

    [Theory]
    [InlineData("it", "=Vero!A1+Foglio2.B2*2,5", "=Vero.A1+Foglio2.B2*2.5")]
    [InlineData("de", "=SUMME('Blatt 1'.A1;Wahr!B2:B3)", "=SUM('Blatt 1'.A1;Wahr.B2:B3)")]
    [InlineData("en", "=Sheet2.A1+True!B2", "=Sheet2.A1+True.B2")]
    public void Both_separators_are_read_and_a_sheet_named_like_a_logical_word_stays_a_sheet(string language, string typed, string canonical) =>
        Assert.Equal(canonical, _localization.ToCanonical(typed, language));

    [Theory]
    [InlineData("Dati!A1:B2", "Dati", "A1:B2")]
    [InlineData("$Dati.$A$1:$Dati.$B$2", "Dati", "A1:B2")]
    [InlineData("'a.b c'.C3", "a.b c", "C3")]
    [InlineData("a.b!C3", "a.b", "C3")]
    [InlineData("Dati.A:C", "Dati", "A:C")]
    [InlineData("tasso.annuo", null, "tasso.annuo")]
    [InlineData("B2", null, "B2")]
    public void References_of_objects_read_both_separators(string text, string? sheet, string local) =>
        Assert.Equal(new PulseOffice.Sheets.Addressing.SheetQualifiedReference(sheet, local), new PulseOffice.Sheets.Addressing.SheetReferenceText().Split(text));

    [Theory]
    [InlineData("'हिन्दी'!A1:B2", "हिन्दी!A1:B2")]
    [InlineData("'हिन्दी'!A1,'Dati 2'!B1", "हिन्दी!A1,'Dati 2'!B1")]
    [InlineData("'It''s'!A1", "'It''s'!A1")]
    [InlineData("Dati!A1", "Dati!A1")]
    [InlineData("A1", "A1")]
    public void Names_with_combining_marks_are_quoted_only_where_references_are_stored(string stored, string shown)
    {
        var references = new PulseOffice.Sheets.Addressing.SheetReferenceText();

        Assert.Equal(shown, references.Displayed(stored));
        if (!stored.Contains(',')) Assert.Equal(stored, references.Stored(shown));
    }

    [Theory]
    [InlineData("#Dati.A1", "#Dati!A1")]
    [InlineData("#'Dati 2'.A1:B2", "#'Dati 2'!A1:B2")]
    [InlineData("#Totale", "#Totale")]
    [InlineData("https://example.com/a.b1", "https://example.com/a.b1")]
    public void Links_to_places_are_shown_with_the_sheet_separator(string link, string shown) =>
        Assert.Equal(shown, new PulseOffice.Sheets.Addressing.SheetReferenceText().DisplayedLink(link));
}
