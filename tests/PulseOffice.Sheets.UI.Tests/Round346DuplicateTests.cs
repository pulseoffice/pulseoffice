using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public class Round346DuplicateTests
{
    [Fact]
    public async Task Removing_duplicates_leaves_the_cells_below_the_range_in_place()
    {
        var scene = new Round206Scene();
        string[] names = ["Name", "Ann", "Bob", "Ann", "Plum", "Fig"];
        for (var row = 0; row < names.Length; row++)
            scene.Sheet.SetValue(new CellAddress(row, 0), CellValue.Text(names[row]));
        scene.Sheet.SetValue(Round206Scene.A("B5"), CellValue.Text("beside Plum"));
        scene.Selection = new CellRange(Round206Scene.A("A1"), Round206Scene.A("A4"));
        var commands = new LedgerDataCommands(scene.Context, Round206Scene.Fake<Engine.Operations.ISheetOutline>(),
            new Engine.Operations.DuplicateRemover(new SelectionWorkArea()),
            new Engine.Operations.SheetCellShift(new Engine.Operations.SheetStructure()), new Round206Status(),
            new Engine.Operations.WorkbookCheckpoints(new Engine.Operations.SheetSnapshots()), Round206Scene.Texts,
            new Round206FixedDuplicatePrompt(new DataDialogs.DuplicateRemovalChoice(true, [0], false)));

        await commands.GetCommands().Single(command => command.Id.Value == "ledger.data.removeDuplicates")
            .Execute(null!, CancellationToken.None);

        Assert.Equal(["Name", "Ann", "Bob", "", "Plum", "Fig"],
            new[] { "A1", "A2", "A3", "A4", "A5", "A6" }.Select(scene.Text).ToArray());
        Assert.Equal("beside Plum", scene.Text("B5"));
    }
}
