using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Sheets.UI;

public sealed class LedgerCellShiftCommands(
    IActiveSheetContext context,
    ISheetCellShift shifts,
    IWorkbookCheckpoints checkpoints,
    PulseOffice.UI.Controls.Popovers.IPopoverService popovers,
    IStatusBarService status,
    ITextCatalog texts,
    PulseOffice.UI.Icons.IIconCatalog icons,
    PulseOffice.Sheets.Styling.ITableLookLayer? tableLooks = null) : LedgerCommandSet(context)
{
    private readonly PulseOffice.Sheets.Styling.ITableLookLayer _tableLooks = tableLooks ?? new PulseOffice.Sheets.Styling.TableLookLayer(new PulseOffice.Document.Tables.TableStylePresets());

    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        Command("ledger.cells.insert", "Ctrl+Plus", insert: true),
        Command("ledger.cells.delete", "Ctrl+Minus", insert: false) with { Irreversible = true },
    ];

    private CommandDefinition Command(string id, string gesture, bool insert) =>
        Prototype(id) with
        {
            DefaultGesture = gesture,
            MenuPath = "sheet/structure",
            ContextPaths = ["cell/cells/block"],
            Surface = CommandSurface.Advanced | CommandSurface.ContextMenu,
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            RequiredSelection = SelectionKind.Cell | SelectionKind.CellRange,
            EnabledWhen = _ => Context.HasTarget,
            Execute = (_, ct) => AskAsync(id, insert, ct),
        };

    private async Task AskAsync(string id, bool insert, CancellationToken ct)
    {
        if (Context.Workbook is not { } workbook) return;
        if (Context.Engine is not { } engine) return;

        var implied = Context.Areas.Select(shifts.ImpliedShift).Distinct().ToList();
        if (implied.Count > 1)
        {
            status.Report(texts["status.areas.refused"], PulseOffice.UI.Controls.Notifications.NotificationSeverity.Warning);
            return;
        }

        var shift = implied[0] ?? await PromptAsync(id, insert, ct).ConfigureAwait(true);
        if (shift is not { } chosen) return;
        Apply(id, insert, workbook, engine, chosen);
    }

    private async Task<CellShift?> PromptAsync(string id, bool insert, CancellationToken ct)
    {
        IReadOnlyList<PulseOffice.UI.Controls.Choices.IconChoice> choices = insert
            ?
            [
                new("right", "cells.shift.right", texts["cells.shift.right"]),
                new("down", "cells.shift.down", texts["cells.shift.down"]),
                new("row", "cells.entireRow", texts["cells.shift.rowAbove"]),
                new("column", "cells.entireColumn", texts["cells.shift.columnBefore"]),
            ]
            :
            [
                new("left", "cells.shift.left", texts["cells.shift.left"]),
                new("up", "cells.shift.up", texts["cells.shift.up"]),
                new("row", "cells.entireRow", texts["cells.shift.row"]),
                new("column", "cells.entireColumn", texts["cells.shift.column"]),
            ];

        var form = new FormPromptView(
            texts[insert ? "cells.insert.explanation" : "cells.delete.explanation"],
            [new PulseOffice.UI.Controls.Choices.IconChoiceField("shift", texts["cells.shift.label"], choices, icons, 1) { ShowLabels = true, Columns = 2 }],
            texts);

        var values = await popovers.ShowAsync<Dictionary<string, object>>(
            form,
            new DialogOptions { TitleKey = $"command.{id}.title" },
            ct).ConfigureAwait(true);

        if (values is null) return null;

        return (CellShift)(int)Convert.ToInt64(
            values["shift"], System.Globalization.CultureInfo.InvariantCulture);
    }

    private IReadOnlyList<CellRange> Blocks(bool insert, CellShift shift)
    {
        if (!HasSeveralAreas) return [Context.Selection];
        var areas = shift switch
        {
            CellShift.EntireRow => Geometry.Spans(Context.Areas.Select(area => new IndexSpan(area.Start.Row, area.End.Row)), joinsNeighbours: !insert)
                .Select(span => new CellRange(new CellAddress(span.First, 0), new CellAddress(span.Last, CellAddress.MaxColumns - 1))),
            CellShift.EntireColumn => Geometry.Spans(Context.Areas.Select(area => new IndexSpan(area.Start.Column, area.End.Column)), joinsNeighbours: !insert)
                .Select(span => new CellRange(new CellAddress(0, span.First), new CellAddress(CellAddress.MaxRows - 1, span.Last))),
            _ => DistinctAreas,
        };
        return shift is CellShift.Down or CellShift.EntireRow
            ? [.. areas.OrderByDescending(area => area.Start.Row)]
            : [.. areas.OrderByDescending(area => area.Start.Column)];
    }

    private void Apply(string id, bool insert, PulseOffice.Sheets.Workbook workbook, PulseOffice.Sheets.Engine.Recalculation.CalculationEngine engine, CellShift shift)
    {
        var sheetIndex = Context.SheetIndex;
        var blocks = Blocks(insert, shift);

        if (insert && blocks.Any(block => !shifts.CanInsert(workbook.Sheets[sheetIndex], block, shift)))
        {
            status.Report(texts["status.cells.wouldSpill"], PulseOffice.UI.Controls.Notifications.NotificationSeverity.Error);
            return;
        }

        if (blocks.Any(block => !shifts.KeepsBlocksWhole(workbook, sheetIndex, block, shift, insert)))
        {
            status.Report(texts["status.cells.wouldSplit"], PulseOffice.UI.Controls.Notifications.NotificationSeverity.Error);
            return;
        }

        Checkpointed(checkpoints, texts[$"command.{id}.title"], () =>
        {
            foreach (var block in blocks)
            {
                if (insert) shifts.Insert(engine, sheetIndex, block, shift);
                else shifts.Delete(engine, sheetIndex, block, shift);
            }
            _tableLooks.Refresh(workbook, sheetIndex);
            return true;
        });

        Context.RequestRefresh();
    }
}
