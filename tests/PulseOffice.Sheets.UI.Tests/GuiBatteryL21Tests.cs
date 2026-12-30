using PulseOffice.Document.Commands;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Evaluation.Functions;
using PulseOffice.Sheets.Engine.Recalculation;
using PulseOffice.Sheets.UI.GridParts;
using PulseOffice.Sheets.Values;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Services;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class GuiBatteryL21Tests
{
    private static readonly ICalculationEngineFactory Engines =
        new ServiceCollection().AddSheetsEngine().BuildServiceProvider().GetRequiredService<ICalculationEngineFactory>();

    private static readonly PulseOffice.Localization.ITextCatalog Texts =
        new PulseOffice.Localization.TextCatalog(PulseOffice.Localization.UiLanguage.English);

    private static T Fake<T>() where T : class => System.Reflection.DispatchProxy.Create<T, LedgerCommandsAuditTests.Inert>();

    private sealed class RecordingStatus : IStatusBarService
    {
        public List<string> Messages { get; } = [];
        public IReadOnlyList<StatusSegment> Segments => [];
        public IReadOnlyList<BackgroundActivity> Activities => [];
        public event EventHandler? Changed { add { } remove { } }
        public StatusSegment Register(string id, StatusSegmentKind kind) => new(id, kind);
        public void Remove(string id) { }
        public void Report(string message, TimeSpan? duration = null) => Messages.Add(message);
        public void DismissTransient() { }
        public void Report(Notification notification) => Messages.Add(notification.Message);
        public void Report(string message, NotificationSeverity severity, NotificationAction? action = null) => Messages.Add(message);
        public BackgroundActivity BeginActivity(string description, CancellationTokenSource? cancellation = null, string? cancelText = null) => new("a", description, cancellation);
        public void EndActivity(BackgroundActivity activity) { }
    }

    private sealed class Pick(Action ended) : IDisposable
    {
        public void Dispose() => ended();
    }

    private sealed class Scene
    {
        public Scene()
        {
            Context.Attach(new SheetTarget
            {
                Workbook = Workbook,
                SheetIndex = 0,
                History = new UndoStack(),
                Engine = Engine,
                Selection = () => Selection,
                WriteSelection = range => Selection = range,
                ReadViewOption = _ => false,
                WriteViewOption = (_, _) => { },
                Refresh = () => Refreshes++,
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
                BeginReferencePick = sink =>
                {
                    Sink = sink;
                    return new Pick(() => Sink = null);
                },
            });
        }

        public Workbook Workbook { get; } = Workbook.CreateDefault();

        public CalculationEngine Engine => _engine ??= Engines.Create(Workbook);

        private CalculationEngine? _engine;

        public ActiveSheetContext Context { get; } = new();

        public CellRange Selection { get; set; } = CellRange.Single(new CellAddress(0, 0));

        public int Refreshes { get; private set; }

        public ISheetReferencePickSink? Sink { get; private set; }

        public RecordingStatus Status { get; } = new();
    }

    private static Task Run(IEnumerable<CommandDefinition> commands, string id) =>
        commands.Single(command => command.Id.Value == id).Execute(null!, CancellationToken.None);

    [Theory]
    [InlineData("ledger.calc.recalculate")]
    [InlineData("ledger.calc.recalculateAll")]
    [InlineData("ledger.calc.automatic")]
    public async Task Recalculation_commands_redraw_the_grid(string id)
    {
        var scene = new Scene();
        var commands = new LedgerCalculationCommands(scene.Context, Fake<Engine.Operations.ISheetSnapshots>(), scene.Status, new SheetEditGuard(), Texts);

        await Run(commands.GetCommands(), id);

        Assert.Equal(1, scene.Refreshes);
    }

    [Fact]
    public async Task Fill_mode_traces_the_clicked_cell_and_ends_on_cancel()
    {
        var scene = new Scene();
        scene.Engine.SetValue(new SheetCell(0, new CellAddress(0, 1)), CellValue.Number(2));
        scene.Engine.SetFormula(new SheetCell(0, new CellAddress(0, 0)), "=B1*2");
        var commands = new LedgerAnalysisCommands(scene.Context, Fake<Engine.Operations.IGoalSeek>(), Fake<Analysis.ISolverFlow>(),
            new Engine.Operations.DependencyTracer(),
            Fake<IDialogService>(), scene.Status, Fake<Dialogs.ISheetReferenceSources>(),
            Fake<Dialogs.ISheetReferenceReader>(), Texts, null!, Fake<DataDialogs.ILedgerDialogProbes>(), new SheetEditGuard(),
            Fake<PulseOffice.UI.Controls.Preview.IDebounceTimerFactory>(), Fake<Engine.Operations.IInvalidDataFinder>(), null!, null!);

        await Run(commands.GetCommands(), "ledger.trace.fillMode");
        Assert.True(commands.FillMode);
        scene.Sink!.SelectionChanged();

        Assert.NotEmpty(scene.Workbook.Sheets[0].TraceArrows);
        scene.Sink.Cancel();
        Assert.False(commands.FillMode);
        Assert.Null(scene.Sink);
    }

    [Fact]
    public async Task Creating_names_from_headers_counts_only_new_names()
    {
        var scene = new Scene();
        var sheet = scene.Workbook.Sheets[0];
        sheet.SetValue(new CellAddress(0, 0), CellValue.Text("Price"));
        sheet.SetValue(new CellAddress(0, 1), CellValue.Text("Qty"));
        scene.Workbook.DefineName(new DefinedName("Price", "$Sheet1.$A$2:$A$3"));
        scene.Selection = new CellRange(new CellAddress(0, 0), new CellAddress(2, 1));
        var source = new Panels.LedgerNameSource(scene.Context, Fake<IDialogService>(), scene.Status, Texts, new Engine.Operations.DefinedNameRules(),
            Fake<Engine.Evaluation.INameAnchoring>(), Fake<Dialogs.ISheetReferenceSources>(), new Engine.Operations.SheetRangeReferences(), new Engine.Operations.DefinedNameRenaming(), Fake<Engine.Localization.IFormulaLocalization>(), new Engine.Parsing.FormulaParser());
        var commands = new LedgerNameCommands(scene.Context, scene.Status, Texts, Fake<PulseOffice.UI.Controls.Panels.IListPanels>(), source, new Round382NamesFromLabelsTests.GuessedSides(), new Engine.Operations.NamesFromLabels(new Engine.Operations.DefinedNameRules()));

        await Run(commands.GetCommands(), "ledger.name.fromLabels");

        Assert.Equal(Texts.Format("names.created", 1), scene.Status.Messages.Last());
    }

    [Fact]
    public async Task The_names_panel_deletes_a_name_as_one_undo_step()
    {
        var scene = new Scene();
        scene.Workbook.DefineName(new DefinedName("Price", "$Sheet1.$A$2:$A$3"));
        var source = new Panels.LedgerNameSource(scene.Context, Fake<IDialogService>(), scene.Status, Texts, new Engine.Operations.DefinedNameRules(),
            Fake<Engine.Evaluation.INameAnchoring>(), Fake<Dialogs.ISheetReferenceSources>(), new Engine.Operations.SheetRangeReferences(), new Engine.Operations.DefinedNameRenaming(), Fake<Engine.Localization.IFormulaLocalization>(), new Engine.Parsing.FormulaParser());
        using var model = new PulseOffice.UI.Controls.Panels.ListPanelModel(source);
        model.Attach();

        Assert.Equal("Price", Assert.Single(model.Rows).Title);
        Assert.True(await model.ActAsync(PulseOffice.UI.Controls.Panels.ListPanelActions.Delete, CancellationToken.None));
        Assert.Empty(scene.Workbook.DefinedNames);
        Assert.Empty(model.Rows);

        scene.Context.History!.Undo();
        Assert.Single(scene.Workbook.DefinedNames);
        Assert.Single(model.Rows);
    }

    [Fact]
    public async Task The_scenarios_panel_reorders_and_deletes_one_step_at_a_time()
    {
        var scene = new Scene();
        var sheet = scene.Workbook.Sheets[0];
        var range = CellRange.Single(CellAddress.First);
        sheet.Scenarios.AddRange([new Scenario { Name = "Low", Range = range, Values = new Dictionary<CellAddress, CellValue>() }, new Scenario { Name = "High", Range = range, Values = new Dictionary<CellAddress, CellValue>() }]);
        var source = new Panels.LedgerScenarioSource(scene.Context, Fake<Engine.Operations.IScenarioManager>(), new Dialogs.ScenarioPlanner(), Fake<IDialogService>(),
            scene.Status, Fake<Dialogs.ISheetReferenceSources>(), Fake<Dialogs.ISheetReferenceReader>(), new SheetEditGuard(), new Engine.Operations.StoredCellSearchText(),
            PulseOffice.Sheets.Formatting.FixedSpreadsheetLocale.Invariant(), Texts, new LocalFormulas(new Engine.Localization.FormulaLocalization(new Engine.Parsing.FormulaParser(), new Engine.Localization.FunctionNameVocabulary()), new Engine.Parsing.FormulaParser(), Texts));
        using var model = new PulseOffice.UI.Controls.Panels.ListPanelModel(source);
        model.Attach();

        model.Select(1);
        Assert.True(await model.ActAsync(Panels.LedgerScenarioSource.Up, CancellationToken.None));
        Assert.Equal(["High", "Low"], sheet.Scenarios.Select(scenario => scenario.Name));
        model.Select(0);
        Assert.True(await model.ActAsync(PulseOffice.UI.Controls.Panels.ListPanelActions.Delete, CancellationToken.None));
        Assert.Equal(["Low"], model.Rows.Select(row => row.Title));

        scene.Context.History!.Undo();
        Assert.Equal(["High", "Low"], model.Rows.Select(row => row.Title));
        Assert.Equal("Low", model.Selected?.Title);
        scene.Context.History.Undo();
        Assert.Equal(["Low", "High"], sheet.Scenarios.Select(scenario => scenario.Name));
    }

    [Fact]
    public async Task Editing_a_scenario_shows_labelled_values_and_stores_the_typed_ones()
    {
        var scene = new Scene();
        var sheet = scene.Workbook.Sheets[0];
        sheet.SetValue(new CellAddress(0, 0), CellValue.Text("Price"));
        var price = new CellAddress(0, 1);
        sheet.Scenarios.Add(new Scenario { Name = "Low", Range = CellRange.Single(price), Values = new Dictionary<CellAddress, CellValue> { [price] = CellValue.Number(5) } });
        var dialogs = new EditingDialogs();
        var source = new Panels.LedgerScenarioSource(scene.Context, Fake<Engine.Operations.IScenarioManager>(), new Dialogs.ScenarioPlanner(), dialogs,
            scene.Status, Fake<Dialogs.ISheetReferenceSources>(), Fake<Dialogs.ISheetReferenceReader>(), new SheetEditGuard(), new Engine.Operations.StoredCellSearchText(),
            PulseOffice.Sheets.Formatting.FixedSpreadsheetLocale.Invariant(), Texts, new LocalFormulas(new Engine.Localization.FormulaLocalization(new Engine.Parsing.FormulaParser(), new Engine.Localization.FunctionNameVocabulary()), new Engine.Parsing.FormulaParser(), Texts));
        using var model = new PulseOffice.UI.Controls.Panels.ListPanelModel(source);
        model.Attach();
        model.Select(0);

        Assert.True(await model.ActAsync(PulseOffice.UI.Controls.Panels.ListPanelActions.Edit, CancellationToken.None));

        Assert.Equal("B1 · Price", dialogs.Labels["value:B1"]);
        Assert.Equal(CellValue.Number(7), sheet.Scenarios[0].Values[price]);
        Assert.Equal("Low", sheet.Scenarios[0].Name);
    }

    [Fact]
    public async Task Alt_text_is_fixed_from_the_accessibility_panel_on_a_protected_sheet()
    {
        var scene = new Scene();
        var sheet = scene.Workbook.Sheets[0];
        scene.Workbook.Properties.Title = "Report";
        sheet.Protection = new SheetProtection { IsEnabled = true };
        sheet.Objects.Add(new PlacedObject
        {
            Id = "g", Anchor = CellAddress.First,
            Content = new PulseOffice.Charts.ChartDefinition { Id = "g", Type = PulseOffice.Charts.ChartType.Column, SourceSheet = sheet.Name, SourceRange = "A1:B3" },
        });
        var source = new Panels.LedgerAccessibilitySource(scene.Context, new PulseOffice.Document.Embedding.AlternativeTextCheck(), new AnsweringDialogs("Sales by month"), Texts);
        using var model = new PulseOffice.UI.Controls.Panels.ListPanelModel(source);
        model.Attach();

        Assert.True(await model.ActAsync(PulseOffice.UI.Controls.Panels.ListPanelActions.Fix, CancellationToken.None));

        Assert.Equal("Sales by month", sheet.Objects[0].Content.Description);
        Assert.Empty(model.Rows);
        scene.Context.History!.Undo();
        Assert.Single(model.Rows);
    }

    private sealed class AnsweringDialogs(string answer) : IDialogService
    {
        public bool IsDialogOpen => false;
        public Task<TResult?> ShowAsync<TResult>(Avalonia.Controls.Control content, DialogOptions options, CancellationToken ct = default) =>
            Task.FromResult((TResult?)(object)new Dictionary<string, object> { ["value"] = answer });
        public Task ShowAsync(Avalonia.Controls.Control content, DialogOptions options, CancellationToken ct = default) => Task.CompletedTask;
        public void Close(object? result) { }
    }

    private sealed class EditingDialogs : IDialogService
    {
        public Dictionary<string, string> Labels { get; } = [];
        public bool IsDialogOpen => false;
        public Task<TResult?> ShowAsync<TResult>(Avalonia.Controls.Control content, DialogOptions options, CancellationToken ct = default)
        {
            var fields = ((PulseOffice.UI.Controls.FormPromptView)content).Fields;
            foreach (var field in fields) Labels[field.Key] = field.Label;
            var answer = fields.OfType<PulseOffice.UI.Controls.TextField>().ToDictionary(field => field.Key, field => (object)(field.Key == "value:B1" ? "7" : field.Initial));
            return Task.FromResult((TResult?)(object)answer);
        }
        public Task ShowAsync(Avalonia.Controls.Control content, DialogOptions options, CancellationToken ct = default) => Task.CompletedTask;
        public void Close(object? result) { }
    }

    [Fact]
    public void Error_values_carry_an_explanation()
    {
        var tips = new CellErrorTips(Texts);

        Assert.Equal(Texts["ledger.errorTip.dividebyzero"], tips.Text(CellValue.FromError(CellError.DivideByZero)));
        Assert.Null(tips.Text(CellValue.Number(1)));
        Assert.All(Enum.GetValues<CellError>().Where(error => error != CellError.None),
            error => Assert.DoesNotContain("ledger.errorTip", tips.Text(CellValue.FromError(error))!));
    }

    [Fact]
    public void Common_functions_have_descriptions_in_every_language()
    {
        var descriptions = new FunctionDescriptions();

        foreach (var language in new[] { "en", "it", "de", "es", "fr" })
            Assert.False(string.IsNullOrEmpty(descriptions.Describe("SUM", language)));
        Assert.Null(descriptions.Describe("NOSUCHFUNCTION", "en"));
    }

    [Fact]
    public void Every_function_of_the_catalogue_has_a_description_in_every_language()
    {
        var descriptions = new FunctionDescriptions();
        var registry = new ServiceCollection().AddSheetsEngine().BuildServiceProvider().GetRequiredService<IFunctionRegistry>();

        var missing = registry.All.Select(function => function.Name)
            .Where(name => new[] { "en", "it", "de", "es", "fr" }.Any(language => string.IsNullOrEmpty(descriptions.Describe(name, language))))
            .ToList();

        Assert.Empty(missing);
    }
}
