using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Sheets.UI;

public sealed class LedgerTableResizeCommands(
    IActiveSheetContext context,
    IDialogService dialogs,
    IStatusBarService status,
    Dialogs.ISheetReferenceSources sources,
    Dialogs.ISheetReferenceReader reader,
    ITextCatalog texts,
    ITableResize tables,
    IWorkbookCheckpoints checkpoints,
    PulseOffice.Sheets.Styling.ITableLookLayer? tableLooks = null) : LedgerCommandSet(context)
{
    private readonly PulseOffice.Sheets.Styling.ITableLookLayer _tableLooks = tableLooks ?? new PulseOffice.Sheets.Styling.TableLookLayer(new PulseOffice.Document.Tables.TableStylePresets());

    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        Prototype("ledger.database.resize") with
        {
            MenuPath = "data/ranges",
            IconKey = "ledger.database.resize",
            Surface = CommandSurface.Advanced,
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => TableAtCursor() is not null && SheetUnprotected,
            UnavailableReasonKeyWhen = _ => TableAtCursor() is null ? "palette.unavailable.noTableAtCursor" : null,
            Execute = (_, ct) => ResizeAsync(ct),
        },
    ];

    private DatabaseRange? TableAtCursor() =>
        Context.HasTarget && Context.Workbook is { } workbook ? workbook.DatabaseRanges.At(Context.SheetIndex, Context.Selection.Start) : null;

    private async Task ResizeAsync(CancellationToken ct)
    {
        if (Context.Workbook is not { } workbook || TableAtCursor() is not { } table) return;

        var values = await dialogs.ShowAsync<Dictionary<string, object>>(
            new FormPromptView(
                texts.Format("database.resize.explanation", table.Name),
                [new RangeField("area", texts["database.range"], table.Range.ToString(), sources.For(Dialogs.ReferenceShape.Range))],
                texts),
            new DialogOptions { TitleKey = "command.ledger.database.resize.title" }, ct).ConfigureAwait(true);

        if (values is null || Context.Workbook != workbook || Context.Engine is not { } engine || workbook.DatabaseRanges.Find(table.Name) is not { } current) return;
        if (reader.Read(workbook, values["area"] as string ?? string.Empty, current.SheetIndex, Dialogs.ReferenceShape.Range)
            is not [{ Range: var range, SheetIndex: var sheetIndex }] || sheetIndex != current.SheetIndex)
        {
            status.Report(texts["database.resize.otherSheet"], NotificationSeverity.Error);
            return;
        }

        if (tables.Refusal(workbook, current, range) is { } refusal)
        {
            status.Report(texts[$"database.resize.refused.{refusal}"], NotificationSeverity.Error);
            return;
        }

        Checkpointed(checkpoints, texts["command.ledger.database.resize.title"], () =>
        {
            tables.Resize(engine, current, range, column => texts.Format("table.insert.ledger.column", column));
            if (workbook.DatabaseRanges.Find(current.Name) is { } resized) _tableLooks.Lay(workbook, current, resized);
            return true;
        });

        Context.RequestRefresh();
        status.Report(texts.Format("database.resized", current.Name, range.ToString()), NotificationSeverity.Success);
    }
}
