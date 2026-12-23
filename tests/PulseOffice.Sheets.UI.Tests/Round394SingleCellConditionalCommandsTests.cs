using PulseOffice.UI.Commands;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class Round394SingleCellConditionalCommandsTests
{
    [Fact]
    public void Clearing_and_the_quick_rules_accept_a_single_cell()
    {
        var commands = new LedgerConditionalRuleCommands(
            GuiBatteryLinuxLTests.Fake<ISheetFormattingService>(), GuiBatteryLinuxLTests.Fake<IActiveSheetContext>(),
            GuiBatteryLinuxLTests.Fake<PulseOffice.UI.Controls.Services.IStatusBarService>(), GuiBatteryLinuxLTests.Fake<ISheetFormatGate>(),
            new PulseOffice.Localization.TextCatalog(PulseOffice.Localization.UiLanguage.English),
            GuiBatteryLinuxLTests.Fake<Engine.Operations.IConditionalRuleRemoval>(), GuiBatteryLinuxLTests.Fake<Engine.Operations.IConditionalRuleInsertion>());

        var definitions = commands.GetCommands().ToList();

        Assert.Equal(5, definitions.Count);
        Assert.All(definitions, command =>
        {
            Assert.True(command.RequiredSelection.HasFlag(SelectionKind.Cell), command.Id.Value);
            Assert.True(command.RequiredSelection.HasFlag(SelectionKind.CellRange), command.Id.Value);
        });
    }
}
