using PulseOffice.UI.Controls.Notifications;
using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Sheets.UI;

public sealed class LedgerDataCommands(
    IActiveSheetContext context,
    ISheetOutline outline,
    IDuplicateRemover duplicates,
    ISheetCellShift shifts,
    IStatusBarService status,
    IWorkbookCheckpoints checkpoints,
    ITextCatalog texts,
    DataDialogs.IDuplicateRemovalPrompt duplicatePrompt,
    ISheetRegions? regions = null,
    PulseOffice.Sheets.Pivot.IPivotItemGrouping? pivotGrouping = null,
    PageLayout.IPrintTitleReferences? titles = null) : LedgerCommandSet(context)
{
    private readonly PageLayout.IPrintTitleReferences _titles = titles ?? new PageLayout.PrintTitleReferences();

    private readonly ISheetRegions _regions = regions ?? new SheetRegions();

    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        Sheet("ledger.print.setRange", "sheet/print", sheet =>
        {
            sheet.PrintRanges.Clear();
            sheet.PrintRanges.AddRange(Context.Areas);

            status.Report(texts.Format("status.print.range", string.Join(", ", Context.Areas.Select(area => area.Start.ToA1() + ":" + area.End.ToA1()))));
        }),

        Sheet("ledger.print.addRange", "sheet/print", sheet =>
        {
            sheet.PrintRanges.AddRange(Context.Areas);
            status.Report(texts.Format("status.print.range", string.Join(", ", Context.Areas.Select(area => area.Start.ToA1() + ":" + area.End.ToA1()))));
        }),

        Sheet("ledger.print.clearRange", "sheet/print", sheet =>
        {
            sheet.PrintRanges.Clear();
            status.Report(texts["status.print.rangeCleared"]);
        }),

        Sheet("ledger.print.repeatRows", "sheet/print", sheet =>
        {
            sheet.PrintTitleRows = _titles.Of(Context.Selection, StructureAxis.Rows);
            status.Report(texts.Format("status.print.repeatRows", _titles.Text(sheet.PrintTitleRows, StructureAxis.Rows)));
        }),

        Sheet("ledger.print.repeatColumns", "sheet/print", sheet =>
        {
            sheet.PrintTitleColumns = _titles.Of(Context.Selection, StructureAxis.Columns);
            status.Report(texts.Format("status.print.repeatColumns", _titles.Text(sheet.PrintTitleColumns, StructureAxis.Columns)));
        }),

        Sheet("ledger.outline.groupRows", "data/outline", sheet =>
        {
            var pivot = pivotGrouping?.Group(Context.Workbook!, sheet.Name, [Context.Selection], new LedgerPivotLabels(texts).Create(), texts["pivot.groupPrefix"])
                ?? PulseOffice.Sheets.Pivot.PivotGroupingOutcome.NotInPivot;
            if (pivot == PulseOffice.Sheets.Pivot.PivotGroupingOutcome.Refused) status.Report(texts["status.pivot.groupRefused"], NotificationSeverity.Warning);
            if (pivot != PulseOffice.Sheets.Pivot.PivotGroupingOutcome.NotInPivot) return;
            outline.Group(sheet, StructureAxis.Rows, Context.Selection.Start.Row, Context.Selection.End.Row);
        }),

        Sheet("ledger.outline.group", "data/outline", sheet =>
        {
            var range = Context.Selection;
            if (range.Start.Row == 0 && range.End.Row == CellAddress.MaxRows - 1)
                outline.Group(sheet, StructureAxis.Columns, range.Start.Column, range.End.Column);
            else outline.Group(sheet, StructureAxis.Rows, range.Start.Row, range.End.Row);
        }) with { DefaultGesture = "Alt+Shift+Right" },

        Sheet("ledger.outline.ungroup", "data/outline", sheet =>
        {
            var range = Context.Selection;
            if (range.Start.Row == 0 && range.End.Row == CellAddress.MaxRows - 1)
                outline.Ungroup(sheet, StructureAxis.Columns, range.Start.Column, range.End.Column);
            else outline.Ungroup(sheet, StructureAxis.Rows, range.Start.Row, range.End.Row);
        }) with { DefaultGesture = "Alt+Shift+Left" },

        Sheet("ledger.outline.groupColumns", "data/outline", sheet =>
        {
            outline.Group(
                sheet, StructureAxis.Columns, Context.Selection.Start.Column, Context.Selection.End.Column);
        }),

        Sheet("ledger.outline.ungroupRows", "data/outline", sheet =>
        {
            var pivot = pivotGrouping?.Ungroup(Context.Workbook!, sheet.Name, [Context.Selection], new LedgerPivotLabels(texts).Create())
                ?? PulseOffice.Sheets.Pivot.PivotGroupingOutcome.NotInPivot;
            if (pivot == PulseOffice.Sheets.Pivot.PivotGroupingOutcome.Refused) status.Report(texts["status.pivot.ungroupRefused"], NotificationSeverity.Warning);
            if (pivot != PulseOffice.Sheets.Pivot.PivotGroupingOutcome.NotInPivot) return;
            outline.Ungroup(sheet, StructureAxis.Rows, Context.Selection.Start.Row, Context.Selection.End.Row);
        }),

        Sheet("ledger.outline.collapse", "data/outline", sheet =>
        {
            var (axis, groups, position) = OutlineTarget(sheet);
            for (var index = 0; index < groups.Count; index++)
                if (groups[index].Contains(position))
                    outline.Collapse(sheet, axis, index);
        }),

        Sheet("ledger.outline.expand", "data/outline", sheet =>
        {
            var (axis, groups, position) = OutlineTarget(sheet);
            for (var index = 0; index < groups.Count; index++)
                if (groups[index].Contains(position))
                    outline.Expand(sheet, axis, index);
        }),

        Prototype("ledger.data.removeDuplicates") with
        {
            Irreversible = true,
            MenuPath = "data/tools",
            Surface = CommandSurface.Common,
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            RequiredSelection = SelectionKind.AnyCell,
            EnabledWhen = _ => Context.HasTarget,
            Execute = (_, ct) => RemoveDuplicatesAsync(ct),
        },
    ];

    private (StructureAxis Axis, List<OutlineGroup> Groups, int Position) OutlineTarget(Worksheet sheet)
    {
        var row = Context.Selection.Start.Row;
        var column = Context.Selection.Start.Column;
        var wholeColumns = Context.Selection.RowCount >= CellAddress.MaxRows;
        return !wholeColumns && sheet.RowGroups.Any(group => group.Contains(row))
            ? (StructureAxis.Rows, sheet.RowGroups, row)
            : (StructureAxis.Columns, sheet.ColumnGroups, column);
    }

    private async Task RemoveDuplicatesAsync(CancellationToken ct)
    {
        if (Context.Workbook is not { } workbook) return;
        if (Context.Engine is not { } engine) return;
        if (Context.History is not { } history) return;

        var sheetIndex = Context.SheetIndex;
        var sheet = workbook.Sheets[sheetIndex];
        if (sheet.Protection.IsEnabled && !sheet.Protection.AllowDeleteRows)
        {
            status.Report(texts["status.protection.deleteRows"], NotificationSeverity.Error, LedgerRemedies.UnprotectSheet);
            return;
        }
        var selection = Context.Selection.IsSingleCell ? _regions.CurrentRegion(sheet, Context.Selection.Start) : Context.Selection;
        if (BoundedToUsed(sheet, selection) is not { } area)
        {
            status.Report(texts["status.duplicates.none"], NotificationSeverity.Warning);
            return;
        }

        var chosen = await duplicatePrompt.AskAsync(sheet, area, history, shown =>
        {
            if (shown.KeyColumns.Count == 0) return;
            var planned = duplicates.Plan(sheet, new DuplicateRemovalRequest(area, shown.HasHeader) { KeyColumns = shown.KeyColumns, CaseSensitive = shown.CaseSensitive });
            if (planned.RowsToRemove.Count > 0) RemoveRows(engine, sheetIndex, area, planned.RowsToRemove);
        }, ct).ConfigureAwait(true);
        if (chosen is not { } choice) return;
        if (choice.KeyColumns.Count == 0)
        {
            status.Report(texts["status.duplicates.noColumns"], NotificationSeverity.Warning);
            return;
        }
        if (!ReferenceEquals(Context.Workbook, workbook) || !ReferenceEquals(Context.Engine, engine) || Context.SheetIndex != sheetIndex)
            return;

        var plan = duplicates.Plan(sheet, new DuplicateRemovalRequest(area, choice.HasHeader) { KeyColumns = choice.KeyColumns, CaseSensitive = choice.CaseSensitive });

        if (plan.RowsToRemove.Count == 0)
        {
            status.Report(texts["status.duplicates.none"], NotificationSeverity.Warning);
            return;
        }

        RemoveRows(engine, sheetIndex, area, plan.RowsToRemove);

        status.Report(texts.Format("status.duplicates.removed", plan.RowsToRemove.Count), NotificationSeverity.Success);
        Context.RequestRefresh();
    }

    private void RemoveRows(Engine.Recalculation.CalculationEngine engine, int sheetIndex, CellRange area, IReadOnlyCollection<int> rows)
    {
        Checkpointed(checkpoints, texts["command.ledger.data.removeDuplicates.title"], () =>
        {
            var removed = 0;
            foreach (var (first, count) in Blocks(rows))
            {
                shifts.Delete(engine, sheetIndex,
                    new CellRange(new CellAddress(first, area.Start.Column), new CellAddress(first + count - 1, area.End.Column)),
                    CellShift.Down);
                removed += count;
            }
            if (area.End.Row + 1 < CellAddress.MaxRows)
                shifts.Insert(engine, sheetIndex,
                    new CellRange(new CellAddress(area.End.Row - removed + 1, area.Start.Column), new CellAddress(area.End.Row, area.End.Column)),
                    CellShift.Down);
            return true;
        });
        Context.RequestRefresh();
    }

    private IEnumerable<(int First, int Count)> Blocks(IEnumerable<int> rows)
    {
        var descending = rows.Distinct().OrderByDescending(row => row).ToList();
        var index = 0;
        while (index < descending.Count)
        {
            var last = descending[index];
            var first = last;
            while (index + 1 < descending.Count && descending[index + 1] == first - 1) first = descending[++index];
            index++;
            yield return (first, last - first + 1);
        }
    }

    private CommandDefinition Sheet(string id, string path, Action<Worksheet> action) =>
        Prototype(id) with
        {
            MenuPath = path,
            Surface = CommandSurface.Advanced,
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.HasTarget,
            Execute = (_, _) =>
            {
                if (Context.Workbook is not { } workbook) return Task.CompletedTask;

                var sheet = workbook.Sheets[Context.SheetIndex];
                if (sheet.Protection.IsEnabled)
                {
                    status.Report(texts["status.protection.format"], NotificationSeverity.Error, LedgerRemedies.UnprotectSheet);
                    return Task.CompletedTask;
                }

                Checkpointed(checkpoints, texts[$"command.{id}.title"], () =>
                {
                    action(sheet);
                    return true;
                });
                Context.RequestRefresh();

                return Task.CompletedTask;
            },
        };
}
