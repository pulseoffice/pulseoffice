using PulseOffice.UI.Controls.Notifications;
using PulseOffice.Data.UI;
using PulseOffice.Document.Commands;
using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Queries;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Sheets.UI;

public sealed class LedgerExternalDataCommands(
    IActiveSheetContext context,
    IDataImportFlow imports,
    ISheetSnapshots snapshots,
    IQueryRefresher queries,
    IStatusBarService status,
    ITextCatalog texts,
    Data.IExternalQueryGate documentQueries,
    PulseOffice.UI.Controls.Panels.IFlowModals modals,
    Data.IQueryFieldSelection? fields = null) : LedgerCommandSet(context)
{
    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        Prototype("data.connections") with
        {
            IconKey = "data.connections",
            MenuPath = "data/external",
            ContextPaths = ["cell/data/external"],
            Surface = CommandSurface.Advanced | CommandSurface.ContextMenu,
            RequiredState = DocumentState.DocumentOpen,
            Execute = (_, ct) => imports.ManageConnectionsAsync(ct),
        },

        Prototype("data.import") with
        {
            IconKey = "data.import",
            MenuPath = "data/external",
            ContextPaths = ["cell/data/external"],
            Surface = CommandSurface.Common | CommandSurface.ContextMenu,
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            Execute = (_, ct) => ImportAsync(ct),
        },
    ];

    public const string TitleKey = "panel.externalData.title";

    private async Task ImportAsync(CancellationToken ct)
    {
        if (Context.Workbook is not { } workbook || Context.Engine is not { } engine || Context.History is not { } history) return;
        await GuidedImportAsync(workbook, engine, history, ct).ConfigureAwait(true);
    }

    private async Task GuidedImportAsync(
        Workbook workbook, Engine.Recalculation.CalculationEngine engine, UndoStack history, CancellationToken ct)
    {
        var sheet = workbook.Sheets[Context.SheetIndex];
        var anchor = Context.Selection.Start;
        var source = new DataSourceStep(imports, texts);
        var session = new PulseOffice.UI.Controls.Panels.LivePreviewSession(history, texts["history.data.import"]);
        var headers = new Avalonia.Controls.CheckBox { Content = texts["data.import.headers"], IsChecked = true };
        var summary = new Avalonia.Controls.TextBlock { TextWrapping = Avalonia.Media.TextWrapping.Wrap };
        Avalonia.Automation.AutomationProperties.SetLiveSetting(summary, Avalonia.Automation.AutomationLiveSetting.Polite);
        var result = new Avalonia.Controls.TextBlock { TextWrapping = Avalonia.Media.TextWrapping.Wrap };
        var placed = false;
        var columns = new QueryFieldList(texts);
        PulseOffice.UI.Controls.Panels.StepFlowView? flow = null;
        DataImportChoice? fetchedFor = null;
        Task<Queries.QueryFetched?>? pending = null;

        Task<Queries.QueryFetched?> FetchedAsync()
        {
            if (source.Choice is not { } choice) return Task.FromResult<Queries.QueryFetched?>(null);
            if (pending is not null && Equals(fetchedFor, choice)) return pending;
            fetchedFor = choice;
            return pending = FetchColumnsAsync(choice);
        }

        async Task<Queries.QueryFetched?> FetchColumnsAsync(DataImportChoice choice)
        {
            summary.Text = columns.Status = texts["status.query.refreshing"];
            var fetched = await FetchAsync(workbook, sheet, Binding(choice, anchor, true), ct).ConfigureAwait(true);
            if (fetched is null) fetchedFor = null;
            columns.Show(fetched?.Result, fetched?.Result is { } rows && fields?.CanChoose(choice.Query.ConnectionId, rows) == true);
            columns.Status = fetched is null ? texts["status.query.cancelled"] : string.Empty;
            flow?.Refresh();
            return fetched;
        }

        async Task ShowAsync()
        {
            session.Revert();
            placed = false;
            if (await FetchedAsync().ConfigureAwait(true) is not { } basis || source.Choice is not { } choice)
            {
                summary.Text = texts["status.query.cancelled"];
                flow?.Refresh();
                return;
            }
            var chosen = basis.Result is { } rows && fields is not null
                ? fields.Choose(choice.Query.ConnectionId, basis.Binding.Query.Sql, rows, columns.Kept)
                : null;
            var shown = basis with
            {
                Result = chosen?.Result ?? basis.Result,
                Binding = basis.Binding with
                {
                    IncludeHeaders = headers.IsChecked == true,
                    Query = basis.Binding.Query with { Sql = chosen?.Sql ?? basis.Binding.Query.Sql },
                },
            };
            session.Show(() => placed = Place(workbook, engine, sheet, shown, history));
            var count = shown.Result?.Rows.Count ?? 0;
            summary.Text = placed
                ? texts.Format("flow.import.previewed", count, anchor.ToA1())
                : texts.Format("status.query.failed", 1);
            result.Text = placed
                ? texts.Format("flow.import.placed", count, anchor.ToA1(), texts["data.import.insert"])
                : summary.Text;
            flow?.Refresh();
        }

        headers.IsCheckedChanged += (_, _) => _ = ShowAsync();
        var preview = new Avalonia.Controls.StackPanel { Spacing = 8, Children = { summary, headers } };
        flow = new PulseOffice.UI.Controls.Panels.StepFlowView(
        [
            source.Step(texts["flow.step.source"]),
            new PulseOffice.UI.Controls.Panels.FlowStep(texts["flow.step.fields"], columns) { Entered = () => _ = FetchedAsync(), Ready = () => columns.Kept.Count > 0 },
            new PulseOffice.UI.Controls.Panels.FlowStep(texts["flow.step.preview"], preview) { Entered = () => _ = ShowAsync(), Ready = () => placed },
            new PulseOffice.UI.Controls.Panels.FlowStep(texts["flow.step.result"], result) { Ready = () => placed },
        ], texts["data.import.insert"], () => Task.FromResult<object?>(true), texts);
        columns.Changed += (_, _) => flow.Refresh();

        var confirmed = false;
        try
        {
            confirmed = await modals.ShowAsync<object>(flow, TitleKey, ct).ConfigureAwait(true) is not null && placed;
        }
        finally
        {
            if (!confirmed) session.Revert();
        }
        if (confirmed) Done();
    }

    private QueryBinding Binding(DataImportChoice choice, PulseOffice.Sheets.Addressing.CellAddress anchor, bool includeHeaders) => new()
    {
        Id = Guid.NewGuid().ToString("N"),
        DisplayName = choice.DisplayName,
        ConnectionId = choice.Query.ConnectionId,
        Query = new Data.QueryDefinition
        {
            Sql = choice.Query.Sql,
            MaxRows = choice.Query.MaxRows,
        },
        Anchor = anchor,
        IncludeHeaders = includeHeaders,
    };

    private async Task<Queries.QueryFetched?> FetchAsync(Workbook workbook, Worksheet sheet, QueryBinding binding, CancellationToken ct)
    {
        documentQueries.Grant(workbook, new Data.ExternalQueryRequest(binding.ConnectionId, binding.Query.Sql));
        status.Report(texts["status.query.refreshing"]);
        try
        {
            return await queries.FetchAsync(workbook, sheet, binding, ct).ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
            status.Report(texts["status.query.cancelled"]);
            return null;
        }
    }

    private bool Place(Workbook workbook, Engine.Recalculation.CalculationEngine engine, Worksheet sheet, Queries.QueryFetched fetched, UndoStack? history)
    {
        var before = snapshots.Capture(sheet);
        var outcome = queries.Write(workbook, fetched);

        if (!outcome.Succeeded || outcome.Value is not { } refreshed)
        {
            status.Report(texts.Format("status.query.failed", outcome.Diagnostics.Count), NotificationSeverity.Error);
            return false;
        }

        sheet.QueryBindings.AddOrUpdate(refreshed);

        var after = snapshots.Capture(sheet);

        history?.Push(new DelegateAction(
            texts["history.data.import"],
            redo: () =>
            {
                snapshots.Restore(engine, workbook.IndexOf(sheet), after);
                sheet.QueryBindings.AddOrUpdate(refreshed);
            },
            undo: () =>
            {
                snapshots.Restore(engine, workbook.IndexOf(sheet), before);
                sheet.QueryBindings.Remove(refreshed.Id);
            }));

        Context.RequestRefresh();
        return true;
    }

    private void Done() => status.Report(texts.Format("status.query.done", 1), NotificationSeverity.Success);
}
