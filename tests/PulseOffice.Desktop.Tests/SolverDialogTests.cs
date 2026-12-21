using PulseOffice.Testing;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Desktop.Composition;
using PulseOffice.Document.Commands;
using PulseOffice.Localization;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Engine.Recalculation;
using PulseOffice.Sheets.UI;
using PulseOffice.Sheets.UI.Analysis;
using PulseOffice.Sheets.UI.DataDialogs;
using PulseOffice.Sheets.UI.Dialogs;
using PulseOffice.Sheets.Values;
using PulseOffice.UI.Controls.Fonts;
using PulseOffice.UI.Controls.Services;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class SolverDialogTests(HeadlessDesktopSession headless)
{
    private sealed class ScriptedDialogs(params Func<Control, object?>[] answers) : IDialogService
    {
        private readonly Queue<Func<Control, object?>> _answers = new(answers);

        public bool IsDialogOpen => false;

        public Task ShowAsync(Control content, DialogOptions options, CancellationToken ct = default) => ShowAsync<object>(content, options, ct);

        public Task<TResult?> ShowAsync<TResult>(Control content, DialogOptions options, CancellationToken ct = default)
        {
            object? completed = null;
            if (content is IDialogContent dialog) dialog.Completed += (_, value) => completed = value;
            var answer = content is SolverProgressView ? null : _answers.Dequeue()(content) ?? completed;
            return Task.FromResult(answer is TResult typed ? typed : default);
        }

        public void Close(object? result) { }
    }

    private sealed class Scene : IAsyncDisposable
    {
        public Scene()
        {
            Provider = ServiceConfiguration.Register(Application.Current!, NullLoggerFactory.Instance, new FontFamilyMappingTable())
                .BuildServiceProvider(ServiceConfiguration.ProviderOptions);
            Workbook = new Workbook();
            Workbook.AddSheet("Plan");
            Engine = Provider.GetRequiredService<ICalculationEngineFactory>().Create(Workbook);
            foreach (var (cell, formula) in new[] { ("C1", "=3*A1+5*B1"), ("C2", "=2*B1"), ("C3", "=3*A1+2*B1") }) Engine.SetFormula(At(cell), formula);
            Engine.SetValue(At("A1"), CellValue.Number(1));
            Engine.SetValue(At("B1"), CellValue.Number(1));
            Context.Attach(new SheetTarget
            {
                Workbook = Workbook, SheetIndex = 0, History = History, Engine = Engine,
                Selection = () => CellRange.Single(At("C1").Address), WriteSelection = _ => { }, ReadViewOption = _ => false, WriteViewOption = (_, _) => { },
                Refresh = () => { }, FreezePanes = (_, _) => { }, SplitPanes = (_, _) => { }, ReadPanesSplit = () => false, ApplyRowFilter = (_, _) => { },
                ReadZoom = () => 1, WriteZoom = _ => { }, ReadSelectedObject = () => null, ReadSelectedObjects = () => [], WriteSelectedObjects = _ => { },
                SelectSheet = _ => { }, WriteSelectedObject = _ => { },
            });
        }

        public ServiceProvider Provider { get; }

        public Workbook Workbook { get; }

        public CalculationEngine Engine { get; }

        public UndoStack History { get; } = new();

        public ActiveSheetContext Context { get; } = new();

        public LedgerDialogKit Kit => Provider.GetRequiredService<LedgerDialogKit>();

        public ISolverDrafts Drafts => Provider.GetRequiredService<ISolverDrafts>();

        public double Value(string a1) => Engine.GetValue(At(a1)).AsNumber();

        public static SheetCell At(string a1) => new(0, CellAddress.TryParseA1(a1, out var address) ? address : default);

        public SolverFlow Flow(IDialogService dialogs)
        {
            var texts = Provider.GetRequiredService<ITextCatalog>();
            return new SolverFlow(Context, Drafts, Provider.GetRequiredService<ISolverSandbox>(), Provider.GetRequiredService<ISolverReports>(),
                new SolverChanges(Context, Provider.GetRequiredService<ISheetEditGuard>(), texts), dialogs, Provider.GetRequiredService<IStatusBarService>(),
                Provider.GetRequiredService<ISheetReferenceSources>(), Provider.GetRequiredService<ISheetRangeReferences>(), texts, Kit);
        }

        public ValueTask DisposeAsync() => Provider.DisposeAsync();
    }

    private static SolverDraft Glass => new("C1", SolverGoal.Maximum, 0, "A1:B1",
        [new("A1", ConstraintOperator.LessOrEqual, "4"), new("C2", ConstraintOperator.LessOrEqual, "12"), new("C3", ConstraintOperator.LessOrEqual, "18")],
        SolverMethod.Linear, SolverOptions.Default);

    [Fact]
    public Task Solving_keeping_and_reporting_is_one_undo_step_and_the_model_stays_with_the_sheet() => headless.Session.Dispatch(async () =>
    {
        await using var scene = new Scene();
        var dialogs = new ScriptedDialogs(
            _ => new SolverChoice(scene.Drafts.Read(scene.Workbook, 0, Glass), Solve: true),
            content =>
            {
                var view = Assert.IsType<SolverResultView>(content);
                foreach (var kind in Enum.GetValues<SolverReportKind>()) view.ReportBox(kind).IsChecked = true;
                view.Confirm();
                return null;
            });

        await scene.Flow(dialogs).RunAsync(CancellationToken.None);

        Assert.Equal((2.0, 6.0, 36.0), (scene.Value("A1"), scene.Value("B1"), scene.Value("C1")));
        Assert.Equal(4, scene.Workbook.Sheets.Count);
        Assert.Equal(SolverMethod.Linear, scene.Workbook.Sheets[0].Solver!.Method);
        var sensitivity = scene.Workbook.Sheets[2].NonEmptyCells().Select(pair => pair.Value.Value).ToList();
        Assert.Contains(CellValue.Number(1.5), sensitivity);
        Assert.Contains(CellValue.Number(4.5), sensitivity);

        scene.History.Undo();
        Assert.False(scene.History.CanUndo);
        Assert.Equal((1.0, 1.0, 1), (scene.Value("A1"), scene.Value("B1"), scene.Workbook.Sheets.Count));
        Assert.Null(scene.Workbook.Sheets[0].Solver);
        scene.History.Redo();
        Assert.Equal((36.0, 4), (scene.Value("C1"), scene.Workbook.Sheets.Count));
    }, CancellationToken.None);

    [Fact]
    public Task Restoring_keeps_the_cells_and_a_model_that_is_not_linear_says_which_cell() => headless.Session.Dispatch(async () =>
    {
        await using var scene = new Scene();
        scene.Engine.SetFormula(Scene.At("C2"), "=A1*B1");
        var message = string.Empty;
        await scene.Flow(new ScriptedDialogs(
            _ => new SolverChoice(scene.Drafts.Read(scene.Workbook, 0, Glass), Solve: true),
            content =>
            {
                var view = Assert.IsType<SolverResultView>(content);
                message = view.Message.Text!;
                view.Confirm();
                return null;
            })).RunAsync(CancellationToken.None);

        Assert.Contains("C2", message, StringComparison.Ordinal);
        Assert.Equal(1, scene.Value("A1"));
        Assert.Single(scene.Workbook.Sheets);

        SolverDraft? reopened = null;
        await scene.Flow(new ScriptedDialogs(content =>
        {
            reopened = Assert.IsType<SolverView>(content).Draft;
            return null;
        })).RunAsync(CancellationToken.None);
        Assert.Equal(("C1", "A1:B1", 3, SolverMethod.Linear), (reopened!.Objective, reopened.Variables, reopened.Constraints.Count, reopened.Method));
    }, CancellationToken.None);

    [Fact]
    public Task The_dialog_shows_the_options_of_the_method_and_checks_every_field() => headless.Session.Dispatch(async () =>
    {
        await using var scene = new Scene();
        var any = new SolverOperandSource(_ => true, null);
        var view = new SolverView(scene.Kit, Glass, new SolverViewSources(any, any, any, any), draft => scene.Drafts.Read(scene.Workbook, 0, draft));
        var window = new Window { Width = 1000, Height = 760, Content = view };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.True(view.CanConfirm, view.Problem);
        Assert.False(view.Number("mutation").IsVisible);
        view.Method.SelectedIndex = (int)SolverMethod.Evolutionary;
        Assert.True(view.Number("mutation").IsVisible);
        Assert.False(view.Number("integerTolerance").IsVisible);

        view.Number("mutation").Text = "250";
        Dispatcher.UIThread.RunJobs();
        Assert.True(view.Number("mutation").ShowsError);
        Assert.False(view.CanConfirm);
        view.Reset.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(0.075, view.Number("mutation").Value);
        Assert.True(view.CanConfirm);

        view.Objective.Text = "A1";
        Dispatcher.UIThread.RunJobs();
        Assert.False(view.CanConfirm);
        window.Close();
    }, CancellationToken.None);

    [Theory]
    [InlineData("A1:B1", ConstraintOperator.LessOrEqual, "D1:D2", "same shape")]
    [InlineData("C2", ConstraintOperator.Integer, "", "only to cells to change")]
    [InlineData("A1", ConstraintOperator.AllDifferent, "", "two cells")]
    [InlineData("ZZ", ConstraintOperator.Equal, "1", "check the cell")]
    [InlineData("C2", ConstraintOperator.LessOrEqual, "=2+", "check the cell")]
    public Task A_wrong_constraint_is_named_with_its_reason(string cell, ConstraintOperator op, string value, string reason) => headless.Session.Dispatch(async () =>
    {
        await using var scene = new Scene();
        scene.Provider.GetRequiredService<ITextCatalog>().Use(UiLanguage.English);
        var reading = scene.Drafts.Read(scene.Workbook, 0, Glass with { Constraints = [Glass.Constraints[0], new(cell, op, value)] });
        Assert.Null(reading.Request);
        Assert.Contains(reason, reading.Problem, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("2", reading.Problem, StringComparison.Ordinal);
    }, CancellationToken.None);
}
