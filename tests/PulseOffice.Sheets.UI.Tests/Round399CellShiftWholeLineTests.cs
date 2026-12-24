using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public class Round399CellShiftWholeLineTests
{
    private static async Task<(IssueFiveScene Scene, AnsweringPopovers Popovers)> RunAsync(string id, CellRange selection)
    {
        var scene = new IssueFiveScene(selection);
        for (var row = 0; row < 3; row++)
            for (var column = 0; column < 3; column++)
                scene.Sheet.SetValue(new CellAddress(row, column), CellValue.Text($"{row}{column}"));
        var popovers = new AnsweringPopovers(new Dictionary<string, object> { ["shift"] = 1 });
        var commands = new LedgerCellShiftCommands(scene.Context, new SheetCellShift(new SheetStructure()),
            new WorkbookCheckpoints(new SheetSnapshots()), popovers, System.Reflection.DispatchProxy.Create<PulseOffice.UI.Controls.Services.IStatusBarService, LedgerCommandsAuditTests.Inert>(), IssueFiveScene.Texts,
            System.Reflection.DispatchProxy.Create<PulseOffice.UI.Icons.IIconCatalog, LedgerCommandsAuditTests.Inert>());
        await commands.GetCommands().Single(command => command.Id.Value == id).Execute(null!, CancellationToken.None);
        return (scene, popovers);
    }

    [Fact]
    public async Task Deleting_a_whole_row_removes_it_without_asking()
    {
        var (scene, popovers) = await RunAsync("ledger.cells.delete",
            new CellRange(new CellAddress(1, 0), new CellAddress(1, CellAddress.MaxColumns - 1)));

        Assert.Null(popovers.Shown);
        Assert.Equal("20", scene.Sheet[new CellAddress(1, 0)].Value.AsText());
        Assert.Equal("22", scene.Sheet[new CellAddress(1, 2)].Value.AsText());
    }

    [Fact]
    public async Task Inserting_before_a_whole_column_shifts_the_column_without_asking()
    {
        var (scene, popovers) = await RunAsync("ledger.cells.insert",
            new CellRange(new CellAddress(0, 0), new CellAddress(CellAddress.MaxRows - 1, 0)));

        Assert.Null(popovers.Shown);
        Assert.Equal("00", scene.Sheet[new CellAddress(0, 1)].Value.AsText());
        Assert.Equal("20", scene.Sheet[new CellAddress(2, 1)].Value.AsText());
    }
}
