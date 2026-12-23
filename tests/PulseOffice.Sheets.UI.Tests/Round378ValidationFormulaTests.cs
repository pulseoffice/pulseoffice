using Avalonia.LogicalTree;
using PulseOffice.Sheets.Engine.Localization;
using PulseOffice.Sheets.Engine.Parsing;
using PulseOffice.Sheets.UI.Dialogs;
using PulseOffice.Testing;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class Round378ValidationFormulaTests
{
    private static readonly UiThreadSession Session = UiThreadSession.StartNew(typeof(LedgerHeadlessApp));

    private static readonly LocalFormulas Italian = new(
        new FormulaLocalization(new FormulaParser(), new FunctionNameVocabulary()), new FormulaParser(),
        new PulseOffice.Localization.TextCatalog(PulseOffice.Localization.UiLanguage.Italian));

    private sealed class NoReference : PulseOffice.UI.Controls.IReferenceSource
    {
        public bool IsValid(string text) => false;

        public PulseOffice.UI.Controls.References.IReferencePicker? Picker => null;
    }

    [Fact]
    public void A_localized_validation_formula_is_stored_canonical_shown_localized_and_accepted_as_a_list_source()
    {
        Assert.Equal("=INDIRECT($D$1)", Italian.Canonical("=INDIRETTO($D$1)"));
        Assert.Equal("INDIRECT($D$1)", Italian.Canonical("INDIRETTO($D$1)"));
        Assert.Equal("=INDIRETTO($D$1)", Italian.Shown("=INDIRECT($D$1)"));
        Assert.True(new FormulaReferenceSource(new NoReference(), Italian).IsValid("=INDIRETTO($D$1)"));
        Assert.False(new FormulaReferenceSource(new NoReference(), Italian).IsValid("=INDIRETTO("));
    }

    [Fact]
    public Task The_dropdown_preview_follows_the_typed_list_range() => Session.Dispatch(() =>
    {
        var initial = new ValidationDraft { Kind = PulseOffice.Sheets.ValidationKind.List, ListFromRange = true };
        var editor = new ValidationCriteriaEditor(
            new ValidationCriteriaField("criteria", initial, new ValidationRules(), new NoReference(), new PulseOffice.UI.Icons.IconCatalog()),
            new PulseOffice.Localization.TextCatalog(PulseOffice.Localization.UiLanguage.English));

        editor.GetLogicalDescendants().OfType<PulseOffice.UI.Controls.RangeFieldControl>().Single().Text = "$B$1:$B$3";
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        Assert.Contains(editor.DropdownShown, item => item.Contains("$B$1:$B$3", StringComparison.Ordinal));
    }, TestContext.Current.CancellationToken);

    [Fact]
    public void A_localized_threshold_formula_of_a_scale_is_stored_canonical()
    {
        var catalog = new PulseOffice.Sheets.UI.Conditional.ConditionalRuleCatalog();
        var completion = new PulseOffice.Sheets.UI.Conditional.ConditionalRuleCompletion(catalog, new FormulaLocalization(new FormulaParser(), new FunctionNameVocabulary()));
        var range = PulseOffice.Sheets.Addressing.CellRange.Single(PulseOffice.Sheets.Addressing.CellAddress.First);
        var rule = catalog.Default(PulseOffice.Sheets.UI.Conditional.ConditionalRuleKind.DataBar, range) with
        {
            Thresholds = [new PulseOffice.Sheets.Formatting.ConditionalThreshold(PulseOffice.Sheets.Formatting.ConditionalThresholdKind.Formula, 0, "MEDIA($A$1:$A$9)")],
        };

        var built = completion.Complete(new PulseOffice.Sheets.UI.Conditional.ConditionalRuleDraft(rule, "", [], ""), [range],
            System.Globalization.CultureInfo.GetCultureInfo("it-IT"), "it");

        Assert.Equal("AVERAGE($A$1:$A$9)", built!.Thresholds[0].Formula);
    }
}
