using PulseOffice.Document.Commands;
using PulseOffice.Localization;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Engine.Recalculation;
using PulseOffice.Sheets.UI.DataDialogs;
using PulseOffice.Sheets.UI.Dialogs;
using PulseOffice.Sheets.Values;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Sheets.UI.Analysis;

public interface ISolverFlow
{
    Task RunAsync(CancellationToken ct);
}

public sealed class SolverFlow(
    IActiveSheetContext context, ISolverDrafts drafts, ISolverSandbox sandbox, ISolverReports reports, ISolverChanges changes,
    IDialogService dialogs, IStatusBarService status, ISheetReferenceSources sources, ISheetRangeReferences references,
    ITextCatalog texts, LedgerDialogKit kit) : ISolverFlow
{
    private readonly TimeSpan _quiet = TimeSpan.FromMilliseconds(200);

    public async Task RunAsync(CancellationToken ct)
    {
        if (context.Workbook is not { } workbook || context.Engine is not { } engine) return;
        var index = context.SheetIndex;
        var sheet = workbook.Sheets[index];
        var draft = drafts.Of(workbook, index, sheet.Solver, context.Selection.Start.ToA1());

        while (true)
        {
            var choice = await dialogs.ShowAsync<SolverChoice>(new SolverView(kit, draft, Sources(workbook, index), typed =>
            {
                draft = typed;
                return drafts.Read(workbook, index, typed);
            }), new DialogOptions { TitleKey = "dialog.solver.title" }, ct).ConfigureAwait(true);
            if (choice is null) return;

            if (!choice.Solve || choice.Reading.Request is not { } request || choice.Reading.Model is not { } model)
            {
                changes.Store(engine, sheet, choice.Reading.Model);
                status.Report(texts["status.analysis.solverSaved"], NotificationSeverity.Success);
                return;
            }

            if (!changes.CanWrite(engine, request.Variables))
            {
                status.Report(texts["status.protection.locked"], NotificationSeverity.Error, LedgerRemedies.UnprotectSheet);
                return;
            }

            var trial = sandbox.Open(engine);
            var outcome = await SolveAsync(trial, request, ct).ConfigureAwait(true);
            if (outcome is null) return;

            var decision = await dialogs.ShowAsync<SolverDecision>(
                new SolverResultView(kit, outcome, Culprit(workbook, index, outcome), !workbook.Protection.Structure, reports.Offered(request, outcome)),
                new DialogOptions { TitleKey = "solver.result.title" }, ct).ConfigureAwait(true) ?? new SolverDecision(false, []);

            if (decision.Back)
            {
                changes.Store(engine, sheet, model);
                continue;
            }

            var limits = decision.Reports.Contains(SolverReportKind.Limits)
                ? await Task.Run(() => trial.Limits(request, outcome, ct), ct).ConfigureAwait(true)
                : [];
            var pages = reports.Build(decision.Reports, new SolverReportInput(workbook, index, model, request, outcome, limits));
            changes.Apply(engine, sheet, model, decision.Keep && outcome.Feasible ? [.. request.Variables.Zip(outcome.Variables)] : [], pages);
            Announce(outcome, decision);
            return;
        }
    }

    private void Announce(SolverOutcome outcome, SolverDecision decision)
    {
        if (!outcome.Feasible) status.Report(texts["status.analysis.noSolution"], NotificationSeverity.Warning);
        else if (!decision.Keep) status.Report(texts["status.analysis.solverRestored"], NotificationSeverity.Info);
        else if (double.IsNaN(outcome.Objective)) status.Report(texts["status.analysis.solverKept"], NotificationSeverity.Success);
        else status.Report(texts.Format(outcome.Status == SolverStatus.Optimal ? "status.analysis.solver" : "status.analysis.solverSettled", outcome.Objective), NotificationSeverity.Success);
    }

    private async Task<SolverOutcome?> SolveAsync(ISolverTrial trial, SolverRequest request, CancellationToken ct)
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var view = new SolverProgressView(kit, stop.Cancel);
        var progress = new Progress<SolverProgress>(view.Report);
        var work = Task.Run(() => trial.Solve(request, progress, stop.Token), CancellationToken.None);

        if (await Task.WhenAny(work, Task.Delay(_quiet, CancellationToken.None)).ConfigureAwait(true) != work)
        {
            var shown = dialogs.ShowAsync<object>(view, new DialogOptions { TitleKey = "solver.progress.title", PreferredWidth = 420 }, CancellationToken.None);
            await Task.WhenAny(work).ConfigureAwait(true);
            view.Finish();
            await shown.ConfigureAwait(true);
        }

        try
        {
            return await work.ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
            return null;
        }
    }

    private SolverViewSources Sources(Workbook workbook, int index) => new(
        sources.For(ReferenceShape.Cell), sources.For(ReferenceShape.RangeList), sources.For(ReferenceShape.Range),
        new SolverOperandSource(text => drafts.IsOperand(workbook, index, text), sources.Picker(ReferenceShape.Range)));

    private string? Culprit(Workbook workbook, int index, SolverOutcome outcome) =>
        outcome.Culprit is { } cell ? references.Qualify(workbook, cell.SheetIndex, cell.Address.ToA1(), index) : null;
}

public interface ISolverChanges
{
    bool CanWrite(CalculationEngine engine, IReadOnlyList<SheetCell> cells);

    void Store(CalculationEngine engine, Worksheet sheet, SolverModel? model);

    void Apply(CalculationEngine engine, Worksheet sheet, SolverModel? model, IReadOnlyList<(SheetCell Cell, double Value)> values, IReadOnlyList<Worksheet> reports);
}

public sealed class SolverChanges(IActiveSheetContext context, ISheetEditGuard guard, ITextCatalog texts) : ISolverChanges
{
    public bool CanWrite(CalculationEngine engine, IReadOnlyList<SheetCell> cells)
    {
        ArgumentNullException.ThrowIfNull(engine);
        ArgumentNullException.ThrowIfNull(cells);
        var workbook = engine.Workbook;
        return cells.All(cell => guard.CanWrite(workbook, workbook.Sheets[cell.SheetIndex], CellRange.Single(cell.Address)));
    }

    public void Store(CalculationEngine engine, Worksheet sheet, SolverModel? model) => Apply(engine, sheet, model, [], []);

    public void Apply(CalculationEngine engine, Worksheet sheet, SolverModel? model, IReadOnlyList<(SheetCell Cell, double Value)> values, IReadOnlyList<Worksheet> reports)
    {
        ArgumentNullException.ThrowIfNull(engine);
        ArgumentNullException.ThrowIfNull(sheet);
        ArgumentNullException.ThrowIfNull(values);
        ArgumentNullException.ThrowIfNull(reports);

        var workbook = engine.Workbook;
        var stored = sheet.Solver;
        var remodelled = model is null ? stored is not null : !model.SameAs(stored);
        if (!remodelled && values.Count == 0 && reports.Count == 0) return;
        var previous = values.Select(entry => (entry.Cell, Content: workbook.Sheets[entry.Cell.SheetIndex][entry.Cell.Address])).ToList();

        void Redo()
        {
            if (remodelled) sheet.Solver = model;
            engine.Batch(() =>
            {
                foreach (var (cell, value) in values) engine.SetValue(cell, CellValue.Number(value));
            });
            foreach (var report in reports) workbook.InsertSheet(report, workbook.Sheets.Count);
            context.RequestRefresh();
        }

        void Undo()
        {
            if (reports.Any(report => context.SheetIndex == workbook.IndexOf(report))) context.SelectSheet(workbook.IndexOf(sheet));
            foreach (var report in reports.Reverse()) workbook.RemoveSheet(report);
            engine.Batch(() =>
            {
                foreach (var (cell, content) in previous)
                {
                    if (content.HasFormula) engine.SetFormula(cell, content.Formula!);
                    else engine.SetValue(cell, content.Value);
                }
            });
            if (remodelled) sheet.Solver = stored;
            context.RequestRefresh();
        }

        Redo();
        context.History?.Push(new DelegateAction(texts["command.ledger.analysis.solver.title"], redo: Redo, undo: Undo));
    }
}
