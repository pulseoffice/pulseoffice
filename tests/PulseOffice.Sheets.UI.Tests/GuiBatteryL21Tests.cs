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
        var commands = new LedgerAnalysisCommands(scene.Context, Fake<Engine.Operations.IGoalSeek>(), Fake<Engine.Operations.ISolver>(),
            Fake<Engine.Operations.IScenarioManager>(), new Engine.Operations.DependencyTracer(), Fake<Analysis.ISolverConstraintRows>(),
            Fake<Dialogs.IScenarioPlanner>(), Fake<IDialogService>(), scene.Status, Fake<Dialogs.ISheetReferenceSources>(),
            Fake<Dialogs.ISheetReferenceReader>(), Texts, null!, Fake<DataDialogs.ILedgerDialogProbes>(), new SheetEditGuard(),
            Fake<PulseOffice.UI.Controls.Preview.IDebounceTimerFactory>(), Fake<Engine.Operations.IInvalidDataFinder>());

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
        var commands = new LedgerNameCommands(scene.Context, Fake<IDialogService>(), scene.Status, Texts,
            new Engine.Operations.DefinedNameRules(), Fake<Engine.Evaluation.INameAnchoring>(), Fake<Dialogs.ISheetReferenceSources>(),
            null!, new Engine.Operations.SheetRangeReferences());

        await Run(commands.GetCommands(), "ledger.name.fromLabels");

        Assert.Equal(Texts.Format("names.created", 1), scene.Status.Messages.Last());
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
}
