using PulseOffice.Document.Commands;
using PulseOffice.Localization;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Values;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Sheets.UI;

public sealed class LedgerFlashFillCommands(
    IActiveSheetContext context,
    IFlashFill flashFill,
    ISheetSnapshots snapshots,
    ISheetEditGuard guard,
    IStatusBarService status,
    ITextCatalog texts) : LedgerCommandSet(context)
{
    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        Prototype("ledger.data.flashFill") with
        {
            MenuPath = "data/tools",
            Surface = CommandSurface.Common,
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            RequiredSelection = SelectionKind.Cell | SelectionKind.CellRange,
            DefaultGesture = "Ctrl+E",
            EnabledWhen = _ => Context.HasTarget,
            Execute = (_, _) =>
            {
                Fill();
                return Task.CompletedTask;
            },
        },
    ];

    private void Fill()
    {
        if (!Context.CommitEntry() || Context.Workbook is not { } workbook || Context.Engine is not { } engine) return;
        var sheet = workbook.Sheets[Context.SheetIndex];
        if (flashFill.Plan(sheet, Context.Selection.Start) is not { } plan)
        {
            status.Report(texts["status.flashFill.none"], NotificationSeverity.Warning);
            return;
        }
        if (!guard.CanWrite(workbook, sheet, plan.Range))
        {
            status.Report(texts["status.protection.locked"], NotificationSeverity.Error, LedgerRemedies.UnprotectSheet);
            return;
        }

        var index = Context.SheetIndex;
        var before = snapshots.Capture(sheet);
        engine.Batch(() =>
        {
            foreach (var (address, value) in plan.Values)
            {
                engine.SetValue(new SheetCell(index, address), value);
                if (plan.StyleId is { } style) sheet.SetStyle(address, style);
            }
        });
        var after = snapshots.Capture(sheet);
        Context.History?.Push(new DelegateAction(
            texts["command.ledger.data.flashFill.title"],
            redo: () =>
            {
                snapshots.Restore(engine, index, after);
                Context.RequestRefresh();
            },
            undo: () =>
            {
                snapshots.Restore(engine, index, before);
                Context.RequestRefresh();
            }));
        Context.RequestRefresh();
        status.Report(texts.Format("status.flashFill.done", plan.Values.Count), NotificationSeverity.Success);
    }
}
