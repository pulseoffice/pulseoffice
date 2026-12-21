using PulseOffice.Localization;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Pivot;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Lists;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Popovers;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Sheets.UI;

public sealed class LedgerPivotLevelCommands(
    IActiveSheetContext context,
    IPivotItemGrouping grouping,
    IWorkbookCheckpoints checkpoints,
    IPopoverService popovers,
    IStatusBarService status,
    ITextCatalog texts) : LedgerCommandSet(context)
{
    private static readonly DateGrouping[] Levels = [DateGrouping.Seconds, DateGrouping.Minutes, DateGrouping.Hours, DateGrouping.Days, DateGrouping.Months, DateGrouping.Quarters, DateGrouping.Years];

    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        Level("ledger.pivot.group", GroupAsync) with { Surface = CommandSurface.Common | CommandSurface.ContextMenu },
        Level("ledger.pivot.ungroup", _ => Run("ledger.pivot.ungroup", "status.pivot.ungroupRefused",
            (workbook, selected) => grouping.Ungroup(workbook, selected.Pivot.DestinationSheet, Context.Selection, Labels))) with { Surface = CommandSurface.Common | CommandSurface.ContextMenu },
        Level("ledger.pivot.expandItem", _ => Run("ledger.pivot.expandItem", null, (workbook, selected) => grouping.ShowDetail(workbook, selected, true, Labels))),
        Level("ledger.pivot.collapseItem", _ => Run("ledger.pivot.collapseItem", "status.pivot.noInnerLevel", (workbook, selected) => grouping.ShowDetail(workbook, selected, false, Labels))),
    ];

    private PivotLabels Labels => new LedgerPivotLabels(texts).Create();

    private CommandDefinition Level(string id, Func<CancellationToken, Task> execute) => Prototype(id) with
    {
        MenuPath = "data/pivot",
        Surface = CommandSurface.Common,
        RequiredState = DocumentState.DocumentOpen,
        ForbiddenState = DocumentState.ReadOnly,
        EnabledWhen = _ => UnderCursor,
        Execute = (_, ct) => execute(ct),
    };

    private bool UnderCursor => Context.Workbook is { } workbook && Context.SelectedObject is null
        && Context.SheetIndex >= 0 && Context.SheetIndex < workbook.Sheets.Count
        && workbook.Pivots.Any(pivot => pivot.DestinationSheet == workbook.Sheets[Context.SheetIndex].Name && pivot.OutputRange is { } output && output.Contains(Context.Selection.Start));

    private PivotItemSelection? Selection()
    {
        if (Context.Workbook is not { } workbook) return null;
        if (!SheetUnprotected)
        {
            status.Report(texts["status.protection.locked"], NotificationSeverity.Error, LedgerRemedies.UnprotectSheet);
            return null;
        }
        if (grouping.SelectedItems(workbook, workbook.Sheets[Context.SheetIndex].Name, Context.Selection) is { } selected) return selected;
        status.Report(texts["status.pivot.selectItems"], NotificationSeverity.Warning);
        return null;
    }

    private async Task GroupAsync(CancellationToken ct)
    {
        if (Selection() is not { } selected || Context.Workbook is not { } workbook) return;
        if (selected.Field.DateGrouping == DateGrouping.None && !HoldsDates(workbook, selected))
        {
            await Run("ledger.pivot.group", "status.pivot.groupRefused",
                (book, chosen) => grouping.Group(book, chosen.Pivot.DestinationSheet, Context.Selection, Labels, texts["pivot.groupPrefix"])).ConfigureAwait(true);
            return;
        }

        var names = Levels.Select(level => texts["pivot.group." + char.ToLowerInvariant(level.ToString()[0]) + level.ToString()[1..]]).ToList();
        var present = selected.Pivot.In(selected.Field.Area).Where(field => field.SourceColumnIndex == selected.Field.SourceColumnIndex).Select(field => field.DateGrouping).ToHashSet();
        if (present.SetEquals([DateGrouping.None])) present = [DateGrouping.Months, DateGrouping.Years];
        var form = new FormPromptView(texts["pivot.levels.explanation"],
            [new ChecklistField("levels", texts["pivot.levels"], names, [.. names.Where((_, at) => present.Contains(Levels[at]))])], texts);
        if (await popovers.ShowAsync<Dictionary<string, object>>(form, new DialogOptions { TitleKey = "command.ledger.pivot.group.title" }, ct).ConfigureAwait(true) is not { } values
            || !ReferenceEquals(Context.Workbook, workbook)) return;
        var chosen = values.GetValueOrDefault("levels") is IEnumerable<string> picked ? picked.ToHashSet(StringComparer.Ordinal) : [];
        await Run("ledger.pivot.group", "status.pivot.groupRefused",
            (book, current) => grouping.GroupDates(book, current, [.. Levels.Where((_, at) => chosen.Contains(names[at]))], Labels, level => names[Array.IndexOf(Levels, level)])).ConfigureAwait(true);
    }

    private bool HoldsDates(Workbook workbook, PivotItemSelection selected)
    {
        if (selected.Field.IsGrouped || selected.Pivot.IsExternal || workbook.FindSheet(selected.Pivot.SourceSheet) is not { } source) return false;
        var range = selected.Pivot.SourceRange;
        for (var row = range.Start.Row + 1; row <= Math.Min(range.End.Row, source.LastUsedRow); row++)
        {
            var address = new Addressing.CellAddress(row, range.Start.Column + selected.Field.SourceColumnIndex);
            if (source.GetValue(address).IsEmpty) continue;
            return source.GetValue(address).Kind == Values.ValueKind.Number
                && workbook.NumberFormats.Get(workbook.Styles.Get(source.StyleIdAt(address)).NumberFormatId).Sections.Any(section => section.ValueKind == Formatting.FormatValueKind.DateTime);
        }
        return false;
    }

    private Task Run(string id, string? refusal, Func<Workbook, PivotItemSelection, PivotGroupingOutcome> change)
    {
        if (Selection() is not { } selected || Context.Workbook is not { } workbook) return Task.CompletedTask;
        var outcome = Checkpointed(checkpoints, texts[$"command.{id}.title"], () => change(workbook, selected),
            done => done is not (PivotGroupingOutcome.Refused or PivotGroupingOutcome.NotInPivot));
        Context.RequestRefresh();
        if (outcome == PivotGroupingOutcome.Refused && refusal is not null) status.Report(texts[refusal], NotificationSeverity.Warning);
        return Task.CompletedTask;
    }
}
