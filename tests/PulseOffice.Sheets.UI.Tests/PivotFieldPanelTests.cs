using Avalonia.Controls;
using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Document.Commands;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Evaluation.Functions;
using PulseOffice.Sheets.Pivot;
using PulseOffice.Sheets.Values;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Services;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class PivotFieldPanelTests
{
    private static readonly PulseOffice.Testing.UiThreadSession Session = PulseOffice.Testing.UiThreadSession.StartNew(typeof(LedgerHeadlessApp));

    private static readonly Engine.Recalculation.ICalculationEngineFactory Engines =
        new ServiceCollection().AddSheetsEngine().BuildServiceProvider()
            .GetRequiredService<Engine.Recalculation.ICalculationEngineFactory>();

    private static readonly PulseOffice.Localization.ITextCatalog Texts =
        new PulseOffice.Localization.TextCatalog(PulseOffice.Localization.UiLanguage.English);

    private static readonly PivotEngine PivotEngine = new(new PivotAggregator(), new PivotGrouping(),
        new PivotFormulas(new Engine.Parsing.FormulaParser()));

    private sealed class RecordingPanelHost : ISidePanelHost
    {
        private readonly List<SidePanelPage> _pages = [];

        public Control? Shown { get; private set; }

        public bool IsOpen => Shown is not null;

        public IReadOnlyList<string> Pages => [.. _pages.Select(page => page.Key)];

        public void Register(SidePanelPage page)
        {
            _pages.RemoveAll(known => known.Key == page.Key);
            _pages.Add(page);
        }

        public void Unregister(string key) => _pages.RemoveAll(page => page.Key == key);

        public Control? Page { get; private set; }

        public void Show(string key)
        {
            Page = _pages.FirstOrDefault(page => page.Key == key)?.Build();
            Shown = Page is ScrollViewer { Content: Control inner } ? inner : Page;
        }

        public void Toggle()
        {
        }

        public void Close() => Shown = null;

        public event EventHandler? Changed
        {
            add { }
            remove { }
        }
    }

    private static (Workbook Workbook, UndoStack History, ActiveSheetContext Context) Scene(int sheet, CellRange selection)
    {
        var workbook = Workbook.CreateDefault();
        var engine = Engines.Create(workbook);
        var data = workbook.Sheets[0];
        string[][] rows = [["Name", "Region", "Amount"], ["a", "n", "5"], ["b", "s", "3"]];
        for (var r = 0; r < rows.Length; r++)
            for (var c = 0; c < 3; c++)
                data.SetValue(new CellAddress(r, c), r > 0 && c == 2 ? CellValue.Number(double.Parse(rows[r][c], System.Globalization.CultureInfo.InvariantCulture)) : CellValue.Text(rows[r][c]));
        if (sheet > 0)
            Assert.True(new PivotCoordinator(PivotEngine, new PivotRenderer()).Apply(workbook, new PivotDefinition
            {
                Id = "p", Name = "Pivot1", SourceSheet = data.Name, SourceRange = new CellRange(new(0, 0), new(2, 2)),
                DestinationSheet = "Pivot1", Destination = CellAddress.First,
                Fields =
                [
                    new PivotField { SourceName = "Name", SourceColumnIndex = 0, Area = PivotArea.Row },
                    new PivotField { SourceName = "Amount", SourceColumnIndex = 2, Area = PivotArea.Value },
                ],
            }, new PivotLabels("Grand total", "{0} total")).Succeeded);

        var history = new UndoStack();
        var context = new ActiveSheetContext();
        context.Attach(Target(workbook, history, engine, sheet, selection));
        return (workbook, history, context);
    }

    private static SheetTarget Target(Workbook workbook, UndoStack history, Engine.Recalculation.CalculationEngine engine, int sheet, CellRange selection) =>
        new()
        {
            Workbook = workbook, SheetIndex = sheet, History = history, Engine = engine,
            Selection = () => selection,
            WriteSelection = _ => { }, ReadViewOption = _ => false, WriteViewOption = (_, _) => { }, Refresh = () => { },
            FreezePanes = (_, _) => { }, SplitPanes = (_, _) => { }, ReadPanesSplit = () => false, ApplyRowFilter = (_, _) => { },
            ReadZoom = () => 1, WriteZoom = _ => { }, ReadSelectedObject = () => null, ReadSelectedObjects = () => [],
            WriteSelectedObjects = _ => { }, SelectSheet = _ => { }, WriteSelectedObject = _ => { },
        };

    private static LedgerPivotCommands Commands(ActiveSheetContext context, ISidePanelHost host, IPivotUpdateCost? cost = null, string sheetName = "Pivot1", PulseOffice.Localization.ITextCatalog? texts = null, AnsweringPopovers? popovers = null) =>
        new(context, new PivotCoordinator(PivotEngine, new PivotRenderer()),
            new StatusBarService(TimeProvider.System, new PulseOffice.UI.Controls.Notifications.NotificationCenter(TimeProvider.System),
                new PulseOffice.UI.Controls.Notifications.NotificationHistory(TimeProvider.System)),
            texts ?? Texts, new Engine.Operations.WorkbookCheckpoints(new Engine.Operations.SheetSnapshots()),
            new DataDialogs.LedgerDialogKit(Texts, System.Reflection.DispatchProxy.Create<PulseOffice.UI.Icons.IIconCatalog, LedgerCommandsAuditTests.Inert>(),
                new PulseOffice.UI.Controls.Dialogs.HelpTextSplitter()),
            PivotEngine, new WorksheetTabPolicy(), panel: host, pivotUpdateCost: cost ?? new CalibratedPivotUpdateCost(),
            popovers: popovers ?? new AnsweringPopovers(new Dictionary<string, object> { ["sheet"] = sheetName }));

    private static Task Run(LedgerPivotCommands commands, string id) =>
        commands.GetCommands().Single(command => command.Id.Value == id).Execute(null!, CancellationToken.None);

    [Fact]
    public async Task Editing_opens_the_field_panel_and_each_move_is_one_undo_step_on_the_live_table()
    {
        var (workbook, history, context) = Scene(1, new CellRange(new(1, 0), new(1, 0)));
        var host = new RecordingPanelHost();
        var commands = Commands(context, host);

        await Run(commands, "ledger.pivot.edit");
        Assert.IsType<ScrollViewer>(host.Page);
        var panel = Assert.IsType<PivotFieldPanel>(host.Shown);

        panel.Model.Place(1, PivotArea.Column);

        Assert.Equal("Region", workbook.Pivots.Single().In(PivotArea.Column).Single().SourceName);
        Assert.False(panel.Pending);
        history.Undo();
        Assert.False(history.CanUndo);
        Assert.Empty(workbook.Pivots.Single().In(PivotArea.Column));
    }

    [Fact]
    public async Task Showing_another_sheet_of_the_workbook_drops_the_field_panel()
    {
        var (workbook, history, context) = Scene(1, new CellRange(new(1, 0), new(1, 0)));
        var host = new RecordingPanelHost();
        var commands = Commands(context, host);
        await Run(commands, "ledger.pivot.edit");
        Assert.NotNull(commands.ShownPanel);

        context.Attach(Target(workbook, history, context.Engine!, 0, CellRange.Single(CellAddress.First)));

        Assert.Null(commands.ShownPanel);
        Assert.DoesNotContain(LedgerPivotCommands.FieldsPageKey, host.Pages);
    }

    [Fact]
    public async Task Update_later_holds_the_changes_until_the_update_button()
    {
        var (workbook, history, context) = Scene(1, new CellRange(new(1, 0), new(1, 0)));
        var host = new RecordingPanelHost();
        await Run(Commands(context, host), "ledger.pivot.edit");
        var panel = (PivotFieldPanel)host.Shown!;
        panel.Deferred = true;

        panel.Model.Place(1, PivotArea.Column);
        panel.Model.Aggregate(2, PivotAggregation.Max);

        Assert.True(panel.Pending);
        Assert.True(panel.UpdateButton.IsEnabled);
        Assert.False(history.CanUndo);
        panel.Commit();
        Assert.Equal(PivotAggregation.Max, workbook.Pivots.Single().In(PivotArea.Value).Single().Aggregation);
        history.Undo();
        Assert.False(history.CanUndo);
    }

    [Fact]
    public async Task Removing_every_value_field_keeps_the_table_and_says_why()
    {
        var (workbook, history, context) = Scene(1, new CellRange(new(1, 0), new(1, 0)));
        var host = new RecordingPanelHost();
        await Run(Commands(context, host), "ledger.pivot.edit");
        var panel = (PivotFieldPanel)host.Shown!;

        panel.Model.Place(2, PivotArea.Unused);

        Assert.Equal(Texts["pivot.needValue"], panel.Note);
        Assert.False(history.CanUndo);
        Assert.Single(workbook.Pivots.Single().In(PivotArea.Value));
    }

    [Fact]
    public async Task Creating_places_a_starter_table_and_opens_the_panel_on_it()
    {
        var (workbook, history, context) = Scene(0, new CellRange(new(0, 0), new(2, 2)));
        var host = new RecordingPanelHost();

        await Run(Commands(context, host), "ledger.data.pivotCreate");

        var pivot = workbook.Pivots.Single();
        Assert.Equal("Name", pivot.In(PivotArea.Row).Single().SourceName);
        Assert.Equal("Amount", pivot.In(PivotArea.Value).Single().SourceName);
        Assert.Equal(pivot.Id, Assert.IsType<PivotFieldPanel>(host.Shown).PivotId);
        history.Undo();
        Assert.Empty(workbook.Pivots);
    }

    [Fact]
    public async Task Creating_puts_the_table_on_the_sheet_named_in_the_popover()
    {
        var (workbook, _, context) = Scene(0, new CellRange(new(0, 0), new(2, 2)));

        await Run(Commands(context, new RecordingPanelHost(), sheetName: " Summary "), "ledger.data.pivotCreate");

        Assert.Equal("Summary", workbook.Pivots.Single().DestinationSheet);
        Assert.NotNull(workbook.FindSheet("Summary"));
    }

    [Theory]
    [InlineData("en", "PivotTable1")]
    [InlineData("it", "Tabella pivot 2")]
    public Task The_suggested_sheet_is_named_in_the_interface_language(string language, string expected) => Session.Dispatch(async () =>
    {
        var (workbook, _, context) = Scene(0, new CellRange(new(0, 0), new(2, 2)));
        workbook.AddSheet("Tabella pivot 1");
        var popovers = new AnsweringPopovers(null);

        await Run(Commands(context, new RecordingPanelHost(), texts: new PulseOffice.Localization.TextCatalog(PulseOffice.Localization.UiLanguage.Of(language)), popovers: popovers), "ledger.data.pivotCreate");

        Assert.Contains(expected, Avalonia.LogicalTree.LogicalExtensions.GetLogicalDescendants(popovers.Shown!).OfType<TextBox>().Select(box => box.Text));
        return true;
    }, CancellationToken.None);

    [Fact]
    public async Task Creating_on_an_existing_sheet_name_is_refused()
    {
        var (workbook, history, context) = Scene(0, new CellRange(new(0, 0), new(2, 2)));
        var host = new RecordingPanelHost();

        await Run(Commands(context, host, sheetName: workbook.Sheets[0].Name), "ledger.data.pivotCreate");

        Assert.Empty(workbook.Pivots);
        Assert.False(history.CanUndo);
        Assert.Null(host.Shown);
    }

    [Fact]
    public Task The_field_search_hides_the_fields_that_do_not_match() => Session.Dispatch(() =>
    {
        var model = new PivotLayoutModel(["Name", "Region", "Amount"]);
        var kit = new DataDialogs.LedgerDialogKit(Texts, System.Reflection.DispatchProxy.Create<PulseOffice.UI.Icons.IIconCatalog, LedgerCommandsAuditTests.Inert>(),
            new PulseOffice.UI.Controls.Dialogs.HelpTextSplitter());
        var editor = new PivotZonesEditor(model, kit, new FixedPreviewer(), new Border());

        editor.SearchText = "reg";
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        Assert.Equal(["Region"], editor.VisibleFieldBoxes.Select(box => (string)box.Content!));
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task Round358_ticking_a_field_keeps_the_same_field_boxes() => Session.Dispatch(() =>
    {
        var model = new PivotLayoutModel(["Name", "Region", "Amount"]);
        var kit = new DataDialogs.LedgerDialogKit(Texts, System.Reflection.DispatchProxy.Create<PulseOffice.UI.Icons.IIconCatalog, LedgerCommandsAuditTests.Inert>(),
            new PulseOffice.UI.Controls.Dialogs.HelpTextSplitter());
        var editor = new PivotZonesEditor(model, kit, new FixedPreviewer(), new Border());
        var before = editor.FieldBoxes;

        before[1].IsChecked = true;

        Assert.Equal(before, editor.FieldBoxes);
        Assert.NotEqual(PivotArea.Unused, model.AreaOf(1));
        model.Place(1, PivotArea.Unused);
        Assert.False(before[1].IsChecked);
    }, TestContext.Current.CancellationToken);

    private sealed class FixedPreviewer : IPivotPreviewer
    {
        public IReadOnlyList<IReadOnlyList<string>> Preview(IReadOnlyList<PivotField> fields, int rows, int columns) => [];

        public IReadOnlyList<string> Items(PivotField field) => [];

        public string ItemLabel(PivotField field, string key) => key;

        public bool IsNumeric(int column) => false;

        public bool IsDate(int column) => false;

        public bool IsFormulaValid(string formula) => true;
    }

    [Fact]
    public void Update_later_starts_on_above_one_hundred_thousand_source_cells()
    {
        IPivotUpdateCost cost = new CalibratedPivotUpdateCost();
        Assert.False(cost.StartsDeferred(20_000, 5));
        Assert.True(cost.StartsDeferred(20_001, 5));
    }

    [Fact]
    public async Task A_large_source_opens_the_panel_with_update_later_on_and_says_why()
    {
        var (workbook, _, context) = Scene(1, new CellRange(new(1, 0), new(1, 0)));
        var host = new RecordingPanelHost();
        await Run(Commands(context, host, new CalibratedPivotUpdateCost(deferredAboveCells: 0)), "ledger.pivot.edit");
        var panel = (PivotFieldPanel)host.Shown!;

        Assert.True(panel.Deferred);
        Assert.Equal(Texts["pivot.panel.deferredLarge"], panel.Note);
        panel.Model.Place(1, PivotArea.Column);
        Assert.Empty(workbook.Pivots.Single().In(PivotArea.Column));
        panel.Deferred = false;
        Assert.Equal("Region", workbook.Pivots.Single().In(PivotArea.Column).Single().SourceName);
    }

    [Fact]
    public async Task A_slow_live_update_switches_update_later_on()
    {
        var (workbook, _, context) = Scene(1, new CellRange(new(1, 0), new(1, 0)));
        var host = new RecordingPanelHost();
        await Run(Commands(context, host, new CalibratedPivotUpdateCost(secondsPerCell: 0, limitSeconds: 0)), "ledger.pivot.edit");
        var panel = (PivotFieldPanel)host.Shown!;
        Assert.False(panel.Deferred);

        panel.Model.Place(1, PivotArea.Column);

        Assert.Equal("Region", workbook.Pivots.Single().In(PivotArea.Column).Single().SourceName);
        Assert.True(panel.Deferred);
        Assert.Equal(Texts["pivot.panel.deferredSlow"], panel.Note);
    }

    [Fact]
    public async Task The_source_range_field_changes_the_source_and_keeps_fields_by_name()
    {
        var (workbook, history, context) = Scene(1, new CellRange(new(1, 0), new(1, 0)));
        var host = new RecordingPanelHost();
        await Run(Commands(context, host), "ledger.pivot.edit");
        var panel = (PivotFieldPanel)host.Shown!;
        Assert.EndsWith("A1:C3", panel.Source.Text);

        panel.Source.Text = "Sheet1!B1:C2";
        panel.CommitSource();

        var pivot = workbook.Pivots.Single();
        Assert.Equal(new CellRange(new(0, 1), new(1, 2)), pivot.SourceRange);
        Assert.Equal(("Amount", 1), (pivot.Fields.Single().SourceName, pivot.Fields.Single().SourceColumnIndex));
        Assert.True(history.CanUndo);

        var reopened = (PivotFieldPanel)host.Shown!;
        reopened.Source.Text = "nowhere";
        reopened.CommitSource();
        Assert.Equal(Texts["pivot.panel.badSource"], reopened.Note);
    }
}
