using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Engine.Recalculation;
using PulseOffice.UI.Commands;

namespace PulseOffice.Sheets.UI;

public sealed class LedgerStructureCommands(
    IActiveSheetContext context,
    ISheetStructure structure,
    IWorkbookCheckpoints checkpoints,
    ISheetRangeFilters rangeFilters,
    ITextCatalog texts,
    PulseOffice.UI.Controls.Services.IStatusBarService status) : LedgerCommandSet(context)
{
    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        Structural("ledger.sheet.insertRowsAbove", StructureAxis.Rows, insertion: true, selection => (selection.Start.Row, selection.RowCount)),
        Structural("ledger.sheet.insertRowsBelow", StructureAxis.Rows, insertion: true, selection => (selection.End.Row + 1, selection.RowCount)),
        Structural("ledger.sheet.deleteRows", StructureAxis.Rows, insertion: false, selection => (selection.Start.Row, selection.RowCount)),
        Structural("ledger.sheet.insertColumnsBefore", StructureAxis.Columns, insertion: true, selection => (selection.Start.Column, selection.ColumnCount)),
        Structural("ledger.sheet.insertColumnsAfter", StructureAxis.Columns, insertion: true, selection => (selection.End.Column + 1, selection.ColumnCount)),
        Structural("ledger.sheet.deleteColumns", StructureAxis.Columns, insertion: false, selection => (selection.Start.Column, selection.ColumnCount)),
    ];

    private void Change(CalculationEngine engine, int sheetIndex, StructureAxis axis, bool insertion, int index, int count)
    {
        switch (axis, insertion)
        {
            case (StructureAxis.Rows, true): structure.InsertRows(engine, sheetIndex, index, count); break;
            case (StructureAxis.Rows, false): structure.DeleteRows(engine, sheetIndex, index, count); break;
            case (StructureAxis.Columns, true): structure.InsertColumns(engine, sheetIndex, index, count); break;
            default: structure.DeleteColumns(engine, sheetIndex, index, count); break;
        }
    }

    private bool Allowed(SheetProtection protection, string id) =>
        !protection.IsEnabled || (id.Contains("delete", StringComparison.Ordinal)
            ? id.Contains("Rows", StringComparison.Ordinal) ? protection.AllowDeleteRows : protection.AllowDeleteColumns
            : id.Contains("Rows", StringComparison.Ordinal) ? protection.AllowInsertRows : protection.AllowInsertColumns);

    private bool Filtered(Workbook workbook, int sheetIndex) =>
        workbook.Sheets[sheetIndex] is { } sheet
        && (sheet.AutoFilter.IsActive || sheet.RangeFilter is not null
            || workbook.DatabaseRanges.All.Any(range => range.SheetIndex == sheetIndex && (range.RangeFilter is not null || range.Filters.Count > 0)));

    private CommandDefinition Structural(string id, StructureAxis axis, bool insertion, Func<PulseOffice.Sheets.Addressing.CellRange, (int Index, int Count)> span) =>
        Prototype(id) with
        {
            MenuPath = "sheet/structure",
            ContextPaths = id.Contains("Rows", StringComparison.Ordinal)
                ? ["cell/cells/rows", "row/structure"]
                : ["cell/cells/columns", "column/structure"],
            Surface = CommandSurface.Common | CommandSurface.ContextMenu,
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            RequiredSelection = SelectionKind.Cell | SelectionKind.CellRange,
            EnabledWhen = _ => Context.HasTarget,
            Execute = (_, _) =>
            {
                if (Context.Workbook is not { } workbook) return Task.CompletedTask;
                if (Context.Engine is not { } engine) return Task.CompletedTask;

                var sheetIndex = Context.SheetIndex;
                var sheet = workbook.Sheets[sheetIndex];
                if (!Allowed(sheet.Protection, id))
                {
                    status.Report(texts["status.protection.format"], PulseOffice.UI.Controls.Notifications.NotificationSeverity.Error, LedgerRemedies.UnprotectSheet);
                    return Task.CompletedTask;
                }

                var (index, count) = span(Context.Selection);
                if (structure.BreaksArrays(workbook, sheetIndex, axis, index, count, insertion))
                {
                    status.Report(texts["status.structure.arrays"], PulseOffice.UI.Controls.Notifications.NotificationSeverity.Error);
                    return Task.CompletedTask;
                }

                Checkpointed(checkpoints, texts[$"command.{id}.title"], () =>
                {
                    Change(engine, sheetIndex, axis, insertion, index, count);
                    if (Filtered(workbook, sheetIndex)) rangeFilters.Refresh(Context, sheet);
                    return true;
                });

                Context.RequestRefresh();
                return Task.CompletedTask;
            },
        };
}
