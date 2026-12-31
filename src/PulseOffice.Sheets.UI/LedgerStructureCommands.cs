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
    PulseOffice.UI.Controls.Services.IStatusBarService status,
    PulseOffice.UI.Controls.Popovers.IPopoverService popovers,
    PulseOffice.UI.Icons.IIconCatalog? icons = null,
    PulseOffice.Sheets.Styling.ITableLookLayer? tableLooks = null) : LedgerCommandSet(context)
{
    private readonly PulseOffice.Sheets.Styling.ITableLookLayer _tableLooks = tableLooks ?? new PulseOffice.Sheets.Styling.TableLookLayer(new PulseOffice.Document.Tables.TableStylePresets());

    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        Structural("ledger.sheet.insertRowsAbove", StructureAxis.Rows, insertion: true, selection => (selection.Start.Row, selection.RowCount)),
        Structural("ledger.sheet.insertRowsBelow", StructureAxis.Rows, insertion: true, selection => (selection.End.Row + 1, selection.RowCount)),
        Structural("ledger.sheet.deleteRows", StructureAxis.Rows, insertion: false, selection => (selection.Start.Row, selection.RowCount)) with { Irreversible = true },
        Structural("ledger.sheet.insertColumnsBefore", StructureAxis.Columns, insertion: true, selection => (selection.Start.Column, selection.ColumnCount)),
        Structural("ledger.sheet.insertColumnsAfter", StructureAxis.Columns, insertion: true, selection => (selection.End.Column + 1, selection.ColumnCount)),
        Structural("ledger.sheet.deleteColumns", StructureAxis.Columns, insertion: false, selection => (selection.Start.Column, selection.ColumnCount)) with { Irreversible = true },
        Counted("ledger.sheet.insertRows", StructureAxis.Rows),
        Counted("ledger.sheet.insertColumns", StructureAxis.Columns),
    ];

    private CommandDefinition Counted(string id, StructureAxis axis) =>
        Structural(id, axis, insertion: true, selection => (0, 0)) with
        {
            Surface = CommandSurface.Advanced | CommandSurface.ContextMenu,
            Execute = (_, ct) => AskAsync(id, axis, ct),
        };

    private async Task AskAsync(string id, StructureAxis axis, CancellationToken ct)
    {
        if (Context.Workbook is null) return;
        var rows = axis == StructureAxis.Rows;
        var selection = Context.Selection;
        IReadOnlyList<PulseOffice.UI.Controls.Choices.IconChoice> places = rows
            ?
            [
                new("before", "ledger.sheet.insertRowsAbove", texts["ledger.insertCount.above"]),
                new("after", "ledger.sheet.insertRowsBelow", texts["ledger.insertCount.below"]),
            ]
            :
            [
                new("before", "ledger.sheet.insertColumnsBefore", texts["ledger.insertCount.left"]),
                new("after", "ledger.sheet.insertColumnsAfter", texts["ledger.insertCount.right"]),
            ];
        var limit = rows ? PulseOffice.Sheets.Addressing.CellAddress.MaxRows : PulseOffice.Sheets.Addressing.CellAddress.MaxColumns;
        var form = new PulseOffice.UI.Controls.FormPromptView(
            texts[rows ? "ledger.insertCount.rowsExplanation" : "ledger.insertCount.columnsExplanation"],
            [
                new PulseOffice.UI.Controls.NumberField("count", texts["ledger.insertCount.count"], rows ? selection.RowCount : selection.ColumnCount, 1, limit, 1) { Integer = true },
                new PulseOffice.UI.Controls.Choices.IconChoiceField("place", texts["ledger.insertCount.place"], places, icons) { ShowLabels = true, Columns = 2 },
            ],
            texts);
        var values = await popovers.ShowAsync<Dictionary<string, object>>(
            form, new PulseOffice.UI.Controls.Services.DialogOptions { TitleKey = $"command.{id}.title" }, ct).ConfigureAwait(true);
        if (values is null) return;

        var count = (int)Math.Clamp(Convert.ToDouble(values["count"], System.Globalization.CultureInfo.InvariantCulture), 1, limit);
        var after = Convert.ToInt64(values["place"], System.Globalization.CultureInfo.InvariantCulture) == 1;
        var index = rows
            ? after ? selection.End.Row + 1 : selection.Start.Row
            : after ? selection.End.Column + 1 : selection.Start.Column;
        Run(id, axis, insertion: true, [(index, Math.Min(count, limit - index))]);
    }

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
                Run(id, axis, insertion, [.. Lines(axis, insertion).Select(span)]);
                return Task.CompletedTask;
            },
        };

    private IEnumerable<PulseOffice.Sheets.Addressing.CellRange> Lines(StructureAxis axis, bool insertion)
    {
        if (!HasSeveralAreas) return [Context.Selection];
        var rows = axis == StructureAxis.Rows;
        var spans = Context.Areas.Select(area => rows
            ? new PulseOffice.Sheets.Addressing.IndexSpan(area.Start.Row, area.End.Row)
            : new PulseOffice.Sheets.Addressing.IndexSpan(area.Start.Column, area.End.Column));
        return Geometry.Spans(spans, joinsNeighbours: !insertion).OrderByDescending(span => span.First).Select(span => rows
            ? new PulseOffice.Sheets.Addressing.CellRange(new(span.First, 0), new(span.Last, 0))
            : new PulseOffice.Sheets.Addressing.CellRange(new(0, span.First), new(0, span.Last)));
    }

    private void Run(string id, StructureAxis axis, bool insertion, IReadOnlyList<(int Index, int Count)> spans)
    {
        if (Context.Workbook is not { } workbook) return;
        if (Context.Engine is not { } engine) return;
        if (spans.All(span => span.Count <= 0)) return;

        var sheetIndex = Context.SheetIndex;
        var sheet = workbook.Sheets[sheetIndex];
        if (!Allowed(sheet.Protection, id))
        {
            status.Report(texts["status.protection.format"], PulseOffice.UI.Controls.Notifications.NotificationSeverity.Error, LedgerRemedies.UnprotectSheet);
            return;
        }

        if (spans.Any(span => structure.BreaksArrays(workbook, sheetIndex, axis, span.Index, span.Count, insertion)))
        {
            status.Report(texts["status.structure.arrays"], PulseOffice.UI.Controls.Notifications.NotificationSeverity.Error);
            return;
        }

        Checkpointed(checkpoints, texts[$"command.{id}.title"], () =>
        {
            foreach (var (index, count) in spans) Change(engine, sheetIndex, axis, insertion, index, count);
            _tableLooks.Refresh(workbook, sheetIndex);
            if (Filtered(workbook, sheetIndex)) rangeFilters.Refresh(Context, sheet);
            return true;
        });

        Context.RequestRefresh();
    }
}
