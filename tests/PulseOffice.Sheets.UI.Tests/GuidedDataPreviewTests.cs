using PulseOffice.Document.Commands;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Values;
using PulseOffice.UI.Controls.Panels;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class GuidedDataPreviewTests
{
    private sealed class PreviewingPrompt(bool confirm) : DataDialogs.IDuplicateRemovalPrompt
    {
        public List<string> Shown { get; } = [];

        public Func<string>? Read { get; set; }

        public Task<DataDialogs.DuplicateRemovalChoice?> AskAsync(Worksheet sheet, CellRange range, CancellationToken ct) =>
            throw new InvalidOperationException();

        public Task<DataDialogs.DuplicateRemovalChoice?> AskAsync(
            Worksheet sheet, CellRange range, UndoStack? history, Action<DataDialogs.DuplicateRemovalChoice> preview, CancellationToken ct)
        {
            var choice = new DataDialogs.DuplicateRemovalChoice(false, [0]);
            var session = new LivePreviewSession(history!, "preview");
            session.Show(() => preview(choice));
            Shown.Add(Read!());
            session.Revert();
            return Task.FromResult(confirm ? choice : null);
        }
    }

    private static async Task<(Round206Scene Scene, PreviewingPrompt Prompt)> Run(bool confirm)
    {
        var scene = new Round206Scene();
        string[] names = ["Ann", "Bob", "Ann"];
        for (var row = 0; row < names.Length; row++)
            scene.Sheet.SetValue(new CellAddress(row, 0), CellValue.Text(names[row]));
        scene.Selection = new CellRange(Round206Scene.A("A1"), Round206Scene.A("A3"));
        var prompt = new PreviewingPrompt(confirm) { Read = () => scene.Text("A3") };
        var commands = new LedgerDataCommands(scene.Context, Round206Scene.Fake<Engine.Operations.ISheetOutline>(),
            new Engine.Operations.DuplicateRemover(new SelectionWorkArea()),
            new Engine.Operations.SheetCellShift(new Engine.Operations.SheetStructure()), new Round206Status(),
            new Engine.Operations.WorkbookCheckpoints(new Engine.Operations.SheetSnapshots()), Round206Scene.Texts, prompt);
        await commands.GetCommands().Single(command => command.Id.Value == "ledger.data.removeDuplicates")
            .Execute(null!, CancellationToken.None);
        return (scene, prompt);
    }

    [Fact]
    public async Task Cancelling_the_preview_leaves_the_sheet_and_history_untouched()
    {
        var (scene, prompt) = await Run(confirm: false);

        Assert.Equal([""], prompt.Shown);
        Assert.Equal("Ann", scene.Text("A3"));
        Assert.False(scene.History.CanUndo);
    }

    [Fact]
    public async Task Confirming_after_the_preview_is_one_undo_step()
    {
        var (scene, _) = await Run(confirm: true);

        Assert.Equal("", scene.Text("A3"));
        scene.History.Undo();
        Assert.Equal("Ann", scene.Text("A3"));
        Assert.False(scene.History.CanUndo);
    }
}
