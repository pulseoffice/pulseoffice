using Avalonia;
using Avalonia.Controls;
using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Document.Commands;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Evaluation.Functions;
using PulseOffice.Sheets.Engine.Recalculation;
using PulseOffice.Sheets.UI.GridParts;
using PulseOffice.Sheets.UI.LedgerViewParts;
using PulseOffice.Sheets.Values;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Theming;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class GuiBatteryL13Tests
{
    private static readonly ICalculationEngineFactory Engines =
        new ServiceCollection().AddSheetsEngine().BuildServiceProvider().GetRequiredService<ICalculationEngineFactory>();

    private static readonly PulseOffice.Localization.ITextCatalog Texts =
        new PulseOffice.Localization.TextCatalog(PulseOffice.Localization.UiLanguage.English);

    private sealed class CountingDialogs(object? answer) : IDialogService
    {
        public int Shown { get; private set; }

        public bool IsDialogOpen => false;

        public Task<TResult?> ShowAsync<TResult>(Control content, DialogOptions options, CancellationToken ct = default)
        {
            Shown++;
            return Task.FromResult((TResult?)answer);
        }

        public Task ShowAsync(Control content, DialogOptions options, CancellationToken ct = default) => Task.CompletedTask;

        public void Close(object? result)
        {
        }
    }

    private static T Fake<T>() where T : class => System.Reflection.DispatchProxy.Create<T, LedgerCommandsAuditTests.Inert>();

    private static (Workbook Workbook, ActiveSheetContext Context) Scene(List<int>? selected = null)
    {
        var workbook = Workbook.CreateDefault();
        workbook.AddSheet("Second");
        var context = new ActiveSheetContext();
        context.Attach(new SheetTarget
        {
            Workbook = workbook,
            SheetIndex = 0,
            History = new UndoStack(),
            Engine = Engines.Create(workbook),
            Selection = () => CellRange.Single(new CellAddress(0, 0)),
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
            ReadSelectedObject = () => null,
            ReadSelectedObjects = () => [],
            WriteSelectedObjects = _ => { },
            SelectSheet = index => selected?.Add(index),
            WriteSelectedObject = _ => { },
        });
        return (workbook, context);
    }

    private static CommandDefinition Command(ActiveSheetContext context, IDialogService dialogs, string id) =>
        new LedgerSheetCommands(context, dialogs, Fake<IStatusBarService>(), Texts,
                new Engine.Operations.SheetDuplicator(), Fake<Engine.Operations.ISheetRenaming>(),
                new Engine.Operations.ChartSheetReferences(), new WorksheetTabPolicy(),
                new DataDialogs.LedgerDialogKit(Texts, Fake<PulseOffice.UI.Icons.IIconCatalog>(), new PulseOffice.UI.Controls.Dialogs.HelpTextSplitter()),
                Fake<IRibbonPaletteBuilder>())
            .GetCommands().Single(command => command.Id.Value == id);

    [Theory]
    [InlineData(false, 1, 2)]
    [InlineData(true, 1, 1)]
    public async Task Deleting_a_sheet_with_data_asks_first(bool answer, int asked, int left)
    {
        var (workbook, context) = Scene();
        workbook.Sheets[0].SetValue(new CellAddress(0, 0), CellValue.Number(1));
        var dialogs = new CountingDialogs(answer);

        await Command(context, dialogs, "ledger.worksheet.delete").Execute(null!, CancellationToken.None);

        Assert.Equal(asked, dialogs.Shown);
        Assert.Equal(left, workbook.Sheets.Count);
    }

    [Fact]
    public async Task Deleting_an_empty_sheet_does_not_ask()
    {
        var (workbook, context) = Scene();
        var dialogs = new CountingDialogs(false);

        await Command(context, dialogs, "ledger.worksheet.delete").Execute(null!, CancellationToken.None);

        Assert.Equal(0, dialogs.Shown);
        Assert.Single(workbook.Sheets);
    }

    [Fact]
    public async Task Duplicating_a_sheet_follows_the_move_or_copy_naming()
    {
        var (workbook, context) = Scene();
        var name = workbook.Sheets[0].Name;

        await Command(context, new CountingDialogs(null), "ledger.worksheet.duplicate").Execute(null!, CancellationToken.None);

        Assert.Equal(name + " (2)", workbook.Sheets[1].Name);
    }

    [Fact]
    public async Task Undoing_a_duplicate_returns_to_the_source_sheet_and_redo_shows_the_copy()
    {
        var selected = new List<int>();
        var (_, context) = Scene(selected);

        await Command(context, new CountingDialogs(null), "ledger.worksheet.duplicate").Execute(null!, CancellationToken.None);
        context.History!.Undo();
        context.History.Redo();

        Assert.Equal([1, 0, 1], selected);
    }

    [Fact]
    public void The_status_bar_sum_skips_hidden_rows_and_columns()
    {
        var sheet = new Worksheet("Data");
        sheet.SetValue(new CellAddress(0, 0), CellValue.Number(1));
        sheet.SetValue(new CellAddress(1, 0), CellValue.Number(10));
        sheet.SetValue(new CellAddress(0, 1), CellValue.Number(100));
        sheet.Layout.HideRow(1);
        sheet.Layout.HideColumns(1, 1);

        var totals = new SelectionSummary().Summarize(sheet, new CellRange(new CellAddress(0, 0), new CellAddress(2, 2)));

        Assert.Equal(1, totals.Sum);
        Assert.Equal(1, totals.Numbers);
    }

    [Fact]
    public void A_right_to_left_sheet_mirrors_pointer_and_screen_coordinates()
    {
        var workbook = Workbook.CreateDefault();
        var viewport = new GridViewport(Engines.Create(workbook), DesignTokens.For(InterfaceDensity.Compact), 0,
            () => new Size(1000, 400), new PulseOffice.Sheets.UI.Outline.OutlineGutter());
        var cell = viewport.CellRect(new CellAddress(0, 0));

        Assert.Equal(cell.X, viewport.ToScreen(cell).X);
        workbook.Sheets[0].RightToLeft = true;

        var screen = viewport.ToScreen(cell);
        Assert.Equal(1000 - cell.Right, screen.X, 6);
        Assert.Equal(new CellAddress(0, 0), viewport.CellAt(viewport.ToLocal(screen.Center)));
        Assert.Equal(SheetGridView.GridPart.RowHeader, viewport.HitTest(viewport.ToLocal(new Point(995, 30))).Part);
    }
}
