using PulseOffice.Document.Commands;
using PulseOffice.Document.Tables;
using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Tables;

namespace PulseOffice.Sheets.UI;

public interface ILedgerTableDesign
{
    bool Apply(DatabaseRange table, string? styleKey, TableBanding banding, string description);
}

public sealed class LedgerTableDesign(
    IActiveSheetContext context,
    ITableStylePresets presets,
    ILedgerTableLooks looks,
    ITableTotals totals,
    IWorkbookCheckpoints checkpoints,
    IStatusBarService status,
    ITextCatalog texts) : ILedgerTableDesign
{
    public bool Apply(DatabaseRange table, string? styleKey, TableBanding banding, string description)
    {
        if (context.Workbook is not { } workbook || context.Engine is not { } engine || context.History is not { } history) return false;
        using var step = history.BeginTransaction(description);
        var current = table;
        if (banding.LastRow != current.HasTotalsRow)
        {
            var before = checkpoints.Capture(workbook);
            var changed = banding.LastRow ? totals.Add(engine, current, texts["table.totals.label"]) : totals.Remove(engine, current);
            if (changed is null)
            {
                status.Report(texts["table.totals.blocked"], NotificationSeverity.Warning);
                banding = banding with { LastRow = false };
            }
            else
            {
                current = changed;
                var after = checkpoints.Capture(workbook);
                history.Push(new DelegateAction(description,
                    redo: () => checkpoints.Restore(engine, workbook, after),
                    undo: () => checkpoints.Restore(engine, workbook, before)));
            }
        }

        var styled = current with { StyleName = styleKey ?? current.StyleName, Banding = banding };
        if (presets.Find(styled.StyleName ?? string.Empty) is { } look)
        {
            var selection = context.Selection;
            context.SelectRange(styled.Range);
            looks.ApplyToSelection(description, look, styled.HasHeader, banding);
            context.SelectRange(selection);
        }
        var previous = workbook.DatabaseRanges.Find(styled.Name) ?? current;
        workbook.DatabaseRanges.Define(styled);
        history.Push(new DelegateAction(description,
            redo: () => workbook.DatabaseRanges.Define(styled),
            undo: () => workbook.DatabaseRanges.Define(previous)));
        context.RequestRefresh();
        return true;
    }
}

public sealed class LedgerTableDesignCommands(
    IActiveSheetContext context,
    ILedgerTableDesign design,
    ITableStyleGallery gallery,
    IWorkbookCheckpoints checkpoints,
    IStatusBarService status,
    ITextCatalog texts) : LedgerCommandSet(context)
{
    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        Command("ledger.table.style", (_, ct) => StyleAsync(ct)),
        Toggle("ledger.table.totalsRow", banding => banding.LastRow, banding => banding with { LastRow = !banding.LastRow }),
        Toggle("ledger.table.bandedRows", banding => banding.BandedRows, banding => banding with { BandedRows = !banding.BandedRows }),
        Toggle("ledger.table.bandedColumns", banding => banding.BandedColumns, banding => banding with { BandedColumns = !banding.BandedColumns }),
        Toggle("ledger.table.firstColumn", banding => banding.FirstColumn, banding => banding with { FirstColumn = !banding.FirstColumn }),
        Toggle("ledger.table.lastColumn", banding => banding.LastColumn, banding => banding with { LastColumn = !banding.LastColumn }),
        Command("ledger.table.convertToRange", (_, _) => ConvertToRange()),
    ];

    private CommandDefinition Command(string id, Func<CommandContext, CancellationToken, Task> execute) => Prototype(id) with
    {
        MenuPath = "data/ranges",
        Surface = CommandSurface.Advanced,
        RequiredState = DocumentState.DocumentOpen,
        ForbiddenState = DocumentState.ReadOnly,
        EnabledWhen = _ => TableAtCursor() is not null && SheetUnprotected,
        UnavailableReasonKeyWhen = _ => TableAtCursor() is null ? "palette.unavailable.noTableAtCursor" : null,
        Execute = execute,
    };

    private CommandDefinition Toggle(string id, Func<TableBanding, bool> state, Func<TableBanding, TableBanding> flip) =>
        Command(id, (_, _) =>
        {
            if (TableAtCursor() is { } table) design.Apply(table, null, flip(Banding(table)), texts[$"command.{id}.title"]);
            return Task.CompletedTask;
        }) with
        {
            CheckedWhen = _ => TableAtCursor() is { } table && state(Banding(table)),
        };

    private TableBanding Banding(DatabaseRange table) => (table.Banding ?? TableBanding.None) with { LastRow = table.HasTotalsRow };

    private DatabaseRange? TableAtCursor() =>
        Context.HasTarget && Context.Workbook is { } workbook ? workbook.DatabaseRanges.At(Context.SheetIndex, Context.Selection.Start) : null;

    private async Task StyleAsync(CancellationToken ct)
    {
        if (TableAtCursor() is not { } table) return;
        if (await gallery.AskAsync("command.ledger.table.style.title", table.StyleName, table.HasHeader, Banding(table), ct).ConfigureAwait(true) is not { } choice) return;
        if (Context.Workbook?.DatabaseRanges.Find(table.Name) is not { } current) return;
        design.Apply(current, choice.Look.Key, choice.Banding, texts["command.ledger.table.style.title"]);
    }

    private Task ConvertToRange()
    {
        if (Context.Workbook is not { } workbook || TableAtCursor() is not { } table) return Task.CompletedTask;
        Checkpointed(checkpoints, texts["command.ledger.table.convertToRange.title"], () => workbook.DatabaseRanges.Remove(table.Name));
        Context.RequestRefresh();
        status.Report(texts.Format("table.converted", table.Name), NotificationSeverity.Success);
        return Task.CompletedTask;
    }
}
