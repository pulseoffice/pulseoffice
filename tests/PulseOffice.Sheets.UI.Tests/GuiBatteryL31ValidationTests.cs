using Avalonia.LogicalTree;
using PulseOffice.Sheets.UI.Dialogs;
using PulseOffice.UI.Theming;
using PulseOffice.Testing;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class GuiBatteryL31ValidationTests
{
    private static readonly UiThreadSession Session = UiThreadSession.StartNew(typeof(LedgerHeadlessApp));

    private sealed class AnyReference : PulseOffice.UI.Controls.IReferenceSource
    {
        public bool IsValid(string text) => true;

        public PulseOffice.UI.Controls.References.IReferencePicker? Picker => null;
    }

    [Fact]
    public Task The_validation_editor_opens_on_an_existing_rule_and_switches_through_every_criterion() => Session.Dispatch(() =>
    {
        var rules = new ValidationRules();
        var initial = new ValidationDraft { Kind = PulseOffice.Sheets.ValidationKind.WholeNumber, Operator = PulseOffice.Sheets.ValidationOperator.Between, First = "1", Second = "9" };
        var field = new ValidationCriteriaField("criteria", initial, rules, new AnyReference(), new PulseOffice.UI.Icons.IconCatalog());
        var editor = new ValidationCriteriaEditor(field, new PulseOffice.Localization.TextCatalog(PulseOffice.Localization.UiLanguage.English), DesignTokens.For(InterfaceDensity.Compact));
        var kinds = editor.GetLogicalDescendants().OfType<PulseOffice.UI.Controls.Choices.IconChoiceGroup>().First();

        for (var index = 0; index < rules.Kinds.Count; index++)
        {
            kinds.SelectedIndex = index;
            Assert.Equal(rules.Kinds[index], editor.Draft.Kind);
        }
        Assert.Equal("1", initial.First);
    }, TestContext.Current.CancellationToken);
}
