using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Values;
using PulseOffice.Testing;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class IssueFiveInsertCountTests
{
    private static readonly UiThreadSession Session = UiThreadSession.StartNew(typeof(LedgerHeadlessApp));

    private static T Fake<T>() where T : class => System.Reflection.DispatchProxy.Create<T, LedgerCommandsAuditTests.Inert>();

    private static LedgerStructureCommands Commands(IssueFiveScene scene, Dictionary<string, object>? answer) =>
        new(scene.Context, new Engine.Operations.SheetStructure(), new Engine.Operations.WorkbookCheckpoints(new Engine.Operations.SheetSnapshots()),
            new SheetRangeFilters(new Engine.Operations.RangeFilterEvaluator(new Engine.Operations.SheetFilterService())), IssueFiveScene.Texts,
            Fake<PulseOffice.UI.Controls.Services.IStatusBarService>(), new AnsweringPopovers(answer), new PulseOffice.UI.Icons.IconCatalog());

    [Fact]
    public Task Three_rows_below_the_selection_are_one_undo_step() => Session.Dispatch(async () =>
    {
        var scene = new IssueFiveScene(new CellRange(new CellAddress(1, 0), new CellAddress(1, 0)));
        scene.Sheet.SetValue(new CellAddress(2, 0), CellValue.Number(7));

        await Commands(scene, new() { ["count"] = 3.0, ["place"] = 1 }).GetCommands()
            .Single(command => command.Id.Value == "ledger.sheet.insertRows").Execute(null!, CancellationToken.None);

        Assert.Equal(CellValue.Number(7), scene.Sheet.GetValue(new CellAddress(5, 0)));
        scene.History.Undo();
        Assert.Equal(CellValue.Number(7), scene.Sheet.GetValue(new CellAddress(2, 0)));
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task Two_columns_to_the_left_move_the_selected_column_right() => Session.Dispatch(async () =>
    {
        var scene = new IssueFiveScene(new CellRange(new CellAddress(0, 1), new CellAddress(0, 1)));
        scene.Sheet.SetValue(new CellAddress(0, 1), CellValue.Number(4));

        await Commands(scene, new() { ["count"] = 2.0, ["place"] = 0 }).GetCommands()
            .Single(command => command.Id.Value == "ledger.sheet.insertColumns").Execute(null!, CancellationToken.None);

        Assert.Equal(CellValue.Number(4), scene.Sheet.GetValue(new CellAddress(0, 3)));
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task A_cancelled_prompt_changes_nothing() => Session.Dispatch(async () =>
    {
        var scene = new IssueFiveScene(new CellRange(CellAddress.First, CellAddress.First));

        await Commands(scene, null).GetCommands()
            .Single(command => command.Id.Value == "ledger.sheet.insertRows").Execute(null!, CancellationToken.None);

        Assert.False(scene.History.CanUndo);
    }, TestContext.Current.CancellationToken);
}
