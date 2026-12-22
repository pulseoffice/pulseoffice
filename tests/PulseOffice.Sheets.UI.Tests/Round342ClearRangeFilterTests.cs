using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Document.Commands;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Evaluation.Functions;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class Round342ClearRangeFilterTests
{
    private static readonly Engine.Recalculation.ICalculationEngineFactory Engines =
        new ServiceCollection()
            .AddSheetsEngine()
            .BuildServiceProvider()
            .GetRequiredService<Engine.Recalculation.ICalculationEngineFactory>();

    private static T Fake<T>() where T : class => System.Reflection.DispatchProxy.Create<T, LedgerCommandsAuditTests.Inert>();

    private static SheetTarget Target(Workbook workbook, int index, UndoStack history, Dictionary<Worksheet, IReadOnlySet<int>?> filtered) => new()
    {
        Workbook = workbook,
        SheetIndex = index,
        History = history,
        Engine = Engines.Create(workbook),
        Selection = () => new CellRange(new CellAddress(0, 0), new CellAddress(3, 1)),
        WriteSelection = _ => { },
        ReadViewOption = _ => false,
        WriteViewOption = (_, _) => { },
        Refresh = () => { },
        FreezePanes = (_, _) => { },
        SplitPanes = (_, _) => { },
        ReadPanesSplit = () => false,
        ApplyRowFilter = (sheet, rows) => filtered[sheet] = rows,
        ReadZoom = () => 1,
        WriteZoom = _ => { },
        ReadSelectedObject = () => null,
        ReadSelectedObjects = () => [],
        WriteSelectedObjects = _ => { },
        SelectSheet = _ => { },
        WriteSelectedObject = _ => { },
    };

    [Fact]
    public async Task Clear_filters_is_enabled_by_an_advanced_filter_and_removes_it()
    {
        var workbook = Workbook.CreateDefault();
        var history = new UndoStack();
        var filtered = new Dictionary<Worksheet, IReadOnlySet<int>?>();
        var context = new ActiveSheetContext();
        context.Attach(Target(workbook, 0, history, filtered));
        var sheet = workbook.Sheets[0];
        sheet.RangeFilter = new SheetRangeFilter(new CellRange(new CellAddress(0, 0), new CellAddress(3, 1)), true, new RangeFilter { UniqueOnly = true });
        var commands = new LedgerFilterCommands(
            context, new SheetRangeFilters(new Engine.Operations.RangeFilterEvaluator(new Engine.Operations.SheetFilterService())), Fake<Engine.Operations.ISheetRegions>(),
            Fake<PulseOffice.UI.Controls.Services.IStatusBarService>(),
            new PulseOffice.Localization.TextCatalog(PulseOffice.Localization.UiLanguage.English),
            null!, Fake<DataDialogs.IFilterColumnFacts>(), Fake<DataDialogs.IFilterCriteriaCodec>(), Fake<Engine.Operations.ISheetSort>(), Fake<ISheetSortGate>());
        var clear = commands.GetCommands().Single(c => c.Id == "ledger.data.filterClear");

        Assert.True(clear.EnabledWhen!(null!));
        await clear.Execute(null!, CancellationToken.None);

        Assert.Null(sheet.RangeFilter);
        history.Undo();
        Assert.NotNull(sheet.RangeFilter);
    }
}
