using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Values;
using PulseOffice.UI.Controls.Search;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public class GuiBatteryL31FindTests
{
    private sealed class Scene
    {
        public Round206Scene Inner { get; } = new();
        public ActiveSheetContext Context { get; } = new();
        public CellAddress? Revealed { get; private set; }

        public Scene()
        {
            Context.Attach(new SheetTarget
            {
                Workbook = Inner.Workbook,
                SheetIndex = 0,
                History = Inner.History,
                Engine = Inner.Engine,
                Selection = () => Inner.Selection,
                WriteSelection = range => Inner.Selection = range,
                ReadViewOption = _ => false,
                WriteViewOption = (_, _) => { },
                Refresh = () => { },
                FreezePanes = (_, _) => { },
                SplitPanes = (_, _) => { },
                ReadPanesSplit = () => false,
                ApplyRowFilter = (_, _) => { },
                ReadZoom = () => 1,
                WriteZoom = _ => { },
                ReadSelectedObject = () => null,
                ReadSelectedObjects = () => [],
                WriteSelectedObjects = _ => { },
                SelectSheet = _ => { },
                WriteSelectedObject = _ => { },
                Reveal = address => Revealed = address,
            });
        }

        public LedgerFindTarget Find() => new(Context, new Round206Status(), Round206Scene.Texts, new SheetEditGuard(),
            new Engine.Operations.WorkbookSearch(), readOnly: false);
    }

    private static FindRequest Request(string query, string replacement = "") => new(query, replacement, new HashSet<string>());

    [Fact]
    public void Find_next_brings_the_found_cell_into_view()
    {
        var scene = new Scene();
        scene.Inner.Sheet.SetValue(Round206Scene.A("B62"), CellValue.Text("mercado"));

        scene.Find().FindNext(Request("mercado"));

        Assert.Equal(Round206Scene.A("B62"), scene.Revealed);
    }

    [Fact]
    public void Replace_changes_the_current_match_and_moves_to_the_next()
    {
        var scene = new Scene();
        scene.Inner.Sheet.SetValue(Round206Scene.A("A1"), CellValue.Text("alfa"));
        scene.Inner.Sheet.SetValue(Round206Scene.A("A3"), CellValue.Text("alfa"));
        var find = scene.Find();

        find.Replace(Request("alfa", "beta"));

        Assert.Equal(["beta", "alfa"], new[] { scene.Inner.Text("A1"), scene.Inner.Text("A3") });
        Assert.Equal(Round206Scene.A("A3"), scene.Inner.Selection.Start);
    }

    [Fact]
    public async Task Remove_duplicates_from_one_cell_works_on_its_current_region()
    {
        var scene = new Round206Scene();
        string[] names = ["Ann", "Bob", "Ann"];
        for (var row = 0; row < names.Length; row++)
            scene.Sheet.SetValue(new CellAddress(row, 0), CellValue.Text(names[row]));
        scene.Selection = CellRange.Single(Round206Scene.A("A2"));
        var commands = new LedgerDataCommands(scene.Context, Round206Scene.Fake<Engine.Operations.ISheetOutline>(),
            new Engine.Operations.DuplicateRemover(new SelectionWorkArea()),
            new Engine.Operations.SheetCellShift(new Engine.Operations.SheetStructure()), new Round206Status(),
            new Engine.Operations.WorkbookCheckpoints(new Engine.Operations.SheetSnapshots()), Round206Scene.Texts,
            new Round206FixedDuplicatePrompt(new DataDialogs.DuplicateRemovalChoice(false, [0])));

        var command = commands.GetCommands().Single(command => command.Id.Value == "ledger.data.removeDuplicates");
        Assert.True(command.RequiredSelection.HasFlag(PulseOffice.UI.Commands.SelectionKind.Cell));
        await command.Execute(null!, CancellationToken.None);

        Assert.Equal(["Ann", "Bob", ""], new[] { scene.Text("A1"), scene.Text("A2"), scene.Text("A3") });
    }
}
