using PulseOffice.Sheets.Addressing;
using PulseOffice.Testing;
using PulseOffice.UI.Controls.Services;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class Round358GoToReferenceTests
{
    private static readonly UiThreadSession Session = UiThreadSession.StartNew(typeof(LedgerHeadlessApp));

    private static T Fake<T>() where T : class => System.Reflection.DispatchProxy.Create<T, LedgerCommandsAuditTests.Inert>();

    [Fact]
    public Task Ctrl_G_takes_a_reference_and_selects_it_in_a_one_sheet_workbook() => Session.Dispatch(async () =>
    {
        var scene = new IssueFiveScene(CellRange.Single(CellAddress.First));
        var commands = new LedgerSheetToolsCommands(scene.Context, new Engine.Operations.SheetOutline(), new Engine.Operations.SheetSnapshots(),
            new AnsweringPopovers(new Dictionary<string, object> { ["reference"] = "D10:E12" }), Fake<IStatusBarService>(), IssueFiveScene.Texts).GetDialogCommands().ToList();

        var goTo = commands.Single(command => command.Id.Value == "ledger.edit.goToReference");
        Assert.Equal("Ctrl+G", goTo.DefaultGesture);
        Assert.Null(commands.Single(command => command.Id.Value == "ledger.worksheet.goTo").DefaultGesture);

        await goTo.Execute(null!, CancellationToken.None);

        Assert.True(CellRange.TryParseA1("D10:E12", out var expected));
        Assert.Equal(expected, scene.Selection);
    }, CancellationToken.None);
}
