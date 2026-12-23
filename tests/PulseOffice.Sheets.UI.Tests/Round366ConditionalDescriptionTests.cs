using PulseOffice.Localization;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Localization;
using PulseOffice.Sheets.Engine.Parsing;
using PulseOffice.Sheets.Formatting;
using PulseOffice.Sheets.UI.Conditional;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class Round366ConditionalDescriptionTests
{
    [Fact]
    public void A_formula_rule_is_described_in_the_interface_language()
    {
        var formulas = new FormulaLocalization(new FormulaParser(), new FunctionNameVocabulary());
        var rule = new ConditionalRule { Range = CellRange.Single(CellAddress.First), Formula = "=B1>AVERAGE($B$1:$B$5)" };

        var shown = new ConditionalRuleCatalog().Describe(rule, new TextCatalog(UiLanguage.Italian), canonical => formulas.ToDisplay(canonical, "it"));

        Assert.Contains("MEDIA(", shown, StringComparison.Ordinal);
        Assert.DoesNotContain("AVERAGE", shown, StringComparison.Ordinal);
    }
}
