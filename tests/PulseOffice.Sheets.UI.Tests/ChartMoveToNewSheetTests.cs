using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Charts;
using PulseOffice.Document.Commands;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Evaluation.Functions;
using PulseOffice.UI.Controls.Charts;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class ChartMoveToNewSheetTests
{
    private static readonly Engine.Recalculation.ICalculationEngineFactory Engines =
        new ServiceCollection().AddSheetsEngine().BuildServiceProvider().GetRequiredService<Engine.Recalculation.ICalculationEngineFactory>();

    private static T Fake<T>() where T : class => System.Reflection.DispatchProxy.Create<T, LedgerCommandsAuditTests.Inert>();

    [Fact]
    public async Task The_selected_chart_moves_to_a_new_sheet_in_one_undoable_step()
    {
        var workbook = Workbook.CreateDefault();
        var sheet = workbook.Sheets[0];
        var placed = new PlacedObject
        {
            Id = "g",
            Anchor = new CellAddress(4, 3),
            Content = new ChartDefinition { Id = "g", Type = ChartType.Column, SourceSheet = sheet.Name, SourceRange = "A1:B3" },
        };
        sheet.Objects.Add(placed);
        var sheets = workbook.Sheets.Count;
        var history = new UndoStack();
        var context = new ActiveSheetContext();
        context.Attach(new SheetTarget
        {
            Workbook = workbook,
            SheetIndex = 0,
            History = history,
            Engine = Engines.Create(workbook),
            Selection = () => CellRange.Single(CellAddress.First),
            WriteSelection = _ => { },
            ReadViewOption = _ => false,
            WriteViewOption = (_, _) => { },
            Refresh = () => { },
            FreezePanes = (_, _) => { },
            SplitPanes = (_, _) => { },
            ReadPanesSplit = () => false,
            ApplyRowFilter = (_, _) => { },
            ReadZoom = () => 1,
            WriteZoom = _ => { },
            ReadSelectedObject = () => placed,
            ReadSelectedObjects = () => [placed],
            WriteSelectedObjects = _ => { },
            SelectSheet = _ => { },
            WriteSelectedObject = _ => { },
        });
        var commands = new LedgerChartCommands(Fake<ISheetFormattingService>(), context, Fake<PulseOffice.UI.Controls.Services.IStatusBarService>(),
            Fake<ISheetImageInsertion>(), Fake<IChartPicker>(),
            Fake<Charts.IChartSettingsMapper>(), Fake<Engine.Operations.IChartDataExtractor>(),
            new PulseOffice.Localization.TextCatalog(PulseOffice.Localization.UiLanguage.English), Fake<PulseOffice.UI.Controls.Formatting.IFormatPanelOpener>(), Fake<PulseOffice.UI.Controls.Formatting.IChartPartFocus>());

        await commands.GetCommands().Single(command => command.Id.Value == "ledger.chart.moveToNewSheet").Execute(null!, CancellationToken.None);

        Assert.Equal(sheets + 1, workbook.Sheets.Count);
        Assert.Empty(sheet.Objects);
        var moved = Assert.Single(workbook.Sheets[1].Objects);
        Assert.Equal(CellAddress.First, moved.Anchor);
        Assert.StartsWith("Chart", workbook.Sheets[1].Name, StringComparison.Ordinal);

        history.Undo();

        Assert.Equal(sheets, workbook.Sheets.Count);
        Assert.Same(placed, Assert.Single(sheet.Objects));
    }
}
