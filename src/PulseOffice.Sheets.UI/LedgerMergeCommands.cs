using PulseOffice.Document.Commands;
using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Engine.Recalculation;
using PulseOffice.Sheets.Values;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Sheets.UI;

public enum MergeHiddenContent { Move, Keep, Empty }

public sealed class LedgerMergeCommands(
    IActiveSheetContext context,
    ISheetMerge merges,
    ISheetSnapshots snapshots,
    ITextCatalog texts,
    IDialogService dialogs) : LedgerCommandSet(context)
{
    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        Command("ledger.merge.centre", sheet => Context.Areas.Any(area => merges.CanMerge(sheet, area)), MergeKind.MergeAndCentre),
        Command("ledger.merge.cells", sheet => Context.Areas.Any(area => merges.CanMerge(sheet, area)), MergeKind.Merge),
        Command("ledger.merge.split", sheet => Context.Areas.Any(area => merges.CanUnmerge(sheet, area)), null),
    ];

    private CommandDefinition Command(string id, Func<Worksheet, bool> applies, MergeKind? kind) =>
        Prototype(id) with
        {
            IconKey = id,
            MenuPath = "format/merge",
            ContextPaths = ["cell/format/merge"],
            Surface = CommandSurface.Common | CommandSurface.ContextMenu,
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            RequiredSelection = SelectionKind.Cell | SelectionKind.CellRange,
            EnabledWhen = _ => Context.Workbook is { } workbook
                && applies(workbook.Sheets[Context.SheetIndex]),
            Execute = (_, ct) => RunAsync(id, kind, ct),
        };

    private async Task RunAsync(string id, MergeKind? kind, CancellationToken ct)
    {
        if (Context.Workbook is not { } workbook) return;
        if (Context.Engine is not { } engine) return;

        var sheetIndex = Context.SheetIndex;
        var sheet = workbook.Sheets[sheetIndex];
        var chosenAreas = DistinctAreas.Where(area => kind is null ? merges.CanUnmerge(sheet, area) : merges.CanMerge(sheet, area)).ToList();
        var treatment = MergeHiddenContent.Keep;
        if (kind is not null && chosenAreas.Any(area => HiddenCells(sheet, sheet.Merges.Expand(area)).Count > 0))
        {
            var answer = await dialogs.ShowAsync<object>(
                new ChoicePromptView(
                    texts["merge.hidden.question"],
                    texts["merge.hidden.explanation"],
                    [
                        new PromptChoice(texts["merge.hidden.move"], MergeHiddenContent.Move, IsDefault: true),
                        new PromptChoice(texts["merge.hidden.keep"], MergeHiddenContent.Keep),
                        new PromptChoice(texts["merge.hidden.empty"], MergeHiddenContent.Empty),
                        new PromptChoice(texts["prompt.cancel"], false, IsCancel: true),
                    ],
                    texts),
                new DialogOptions { TitleKey = $"command.{id}.title", PreferredWidth = 480, CanCancelWithEscape = true },
                ct).ConfigureAwait(true);
            if (answer is not MergeHiddenContent chosen) return;
            treatment = chosen;
        }

        var before = snapshots.Capture(sheet);
        foreach (var area in chosenAreas)
        {
            if (kind is { } merging)
            {
                var hidden = HiddenCells(sheet, sheet.Merges.Expand(area));
                var region = merges.Merge(workbook, sheet, area, merging);
                Settle(engine, sheetIndex, sheet, region, hidden, treatment);
            }
            else merges.Unmerge(sheet, area);
        }

        var after = snapshots.Capture(sheet);

        Context.History?.Push(new DelegateAction(
            texts[$"command.{id}.title"],
            redo: () => snapshots.Restore(engine, sheetIndex, after),
            undo: () => snapshots.Restore(engine, sheetIndex, before)));

        Context.RequestRefresh();
    }

    private static List<CellAddress> HiddenCells(Worksheet sheet, CellRange region) =>
        [.. region.Cells().Where(address => address != region.Start && sheet[address] is var cell && (cell.HasFormula || cell.Value.Kind != ValueKind.Empty))];

    private static void Settle(
        CalculationEngine engine, int sheetIndex, Worksheet sheet, CellRange region, IReadOnlyList<CellAddress> hidden, MergeHiddenContent treatment)
    {
        if (hidden.Count == 0 || treatment == MergeHiddenContent.Keep) return;
        engine.Batch(() =>
        {
            if (treatment == MergeHiddenContent.Move)
            {
                var parts = new[] { region.Start }.Concat(hidden)
                    .Select(address => sheet[address].Value)
                    .Where(value => value.Kind != ValueKind.Empty)
                    .Select(value => value.ToString())
                    .Where(text => text.Length > 0);
                engine.SetValue(new SheetCell(sheetIndex, region.Start), CellValue.Text(string.Join(' ', parts)));
            }

            foreach (var address in hidden)
                engine.SetValue(new SheetCell(sheetIndex, address), CellValue.Empty);
        });
    }
}
