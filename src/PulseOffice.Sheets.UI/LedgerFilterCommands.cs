using PulseOffice.UI.Controls.Notifications;
using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Sheets.UI;

public sealed class LedgerFilterCommands(
    IActiveSheetContext context,
    ISheetRangeFilters rangeFilters,
    ISheetRegions regions,
    IStatusBarService status,
    ITextCatalog texts,
    DataDialogs.LedgerDialogKit kit,
    DataDialogs.IFilterColumnFacts facts,
    DataDialogs.IFilterCriteriaCodec codec,
    ISheetSort sorter,
    ISheetSortGate sortGate,
    DataDialogs.IFilterMenuPreviews? previews = null,
    PulseOffice.UI.Controls.IAnchoredPanelPopup? popup = null) : LedgerCommandSet(context)
{
    private const double PopupWidth = 340;

    private readonly DataDialogs.IFilterMenuPreviews _previews = previews ?? new DataDialogs.FilterMenuPreviews();
    private readonly PulseOffice.UI.Controls.IAnchoredPanelPopup _popup = popup ?? new PulseOffice.UI.Controls.AnchoredPanelPopup();

    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        Prototype("ledger.data.autoFilter") with
        {
            IconKey = "ledger.data.autoFilter",
            MenuPath = "data/filter",
            ContextPaths = ["cell/data"],
            DefaultGesture = "Ctrl+Shift+L",
            Surface = CommandSurface.Common | CommandSurface.ContextMenu,
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.HasTarget,
            Execute = (_, _) =>
            {
                Toggle();
                return Task.CompletedTask;
            },
        },

        Prototype("ledger.data.filterClear") with
        {
            MenuPath = "data",
            Surface = CommandSurface.Common,
            RequiredState = DocumentState.DocumentOpen,
            RequiredSelection = SelectionKind.Cell | SelectionKind.CellRange,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.Workbook is { } workbook
                && (workbook.Sheets[Context.SheetIndex].AutoFilter.Filters.Count > 0
                    || rangeFilters.Stored(workbook, Context.SheetIndex, Context.Selection) is not null),
            Execute = (_, _) =>
            {
                ClearAll();
                return Task.CompletedTask;
            },
        },
    ];

    private void ClearAll()
    {
        if (Context.Workbook is not { } workbook) return;

        var sheet = workbook.Sheets[Context.SheetIndex];
        var ranged = rangeFilters.Stored(workbook, Context.SheetIndex, Context.Selection);
        if (Refused(sheet) || (sheet.AutoFilter.Filters.Count == 0 && ranged is null)) return;

        if (sheet.AutoFilter.Filters.Count > 0)
        {
            var before = sheet.AutoFilter.Save();
            sheet.AutoFilter.Clear();
            Record(sheet, before);
        }

        if (ranged is not null)
            rangeFilters.Store(Context, sheet, ranged.Range, ranged.HasHeader, null, texts["command.ledger.data.filterClear.title"]);
        else rangeFilters.Refresh(Context, sheet);
        status.Report(texts["filter.cleared"]);
    }

    private bool Refused(Worksheet sheet)
    {
        if (sheet.Protection is not { IsEnabled: true, AllowFilter: false }) return false;

        status.Report(texts["status.protection.filter"], NotificationSeverity.Error, LedgerRemedies.UnprotectSheet);
        return true;
    }

    public async Task ShowMenuAsync(FilterMenuRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (Context.Workbook is not { } workbook) return;

        var columnOffset = request.Column;
        var sheetIndex = Context.SheetIndex;
        var sheet = workbook.Sheets[sheetIndex];
        if (sheet.AutoFilter.Range is not { } range || Refused(sheet)) return;

        var header = sheet[new CellAddress(range.Start.Row, range.Start.Column + columnOffset)]
            .Value.ToString();

        var column = facts.Read(sheet, range, columnOffset, sheet.AutoFilter.HasHeader, workbook.Styles, workbook.NumberFormats);

        var current = sheet.AutoFilter.For(columnOffset);
        var preview = _previews.For(sheet, range, columnOffset, sheet.AutoFilter.HasHeader, workbook.Styles);
        var title = header.Length > 0 ? header : texts["filter.column"];
        var answer = await _popup.ShowAsync(
            new PulseOffice.UI.Controls.AnchoredPanelRequest(request.Host, request.Anchor, texts.Format("filter.popup.name", title)) { Width = PopupWidth },
            new FilterMenuView(
                title,
                column,
                current,
                kit,
                codec,
                preview: candidate => preview.ShownRows(Filter(columnOffset, candidate)),
                passing: preview.PassingValues(current)),
            ct).ConfigureAwait(true);

        if (answer is not FilterChoice choice || Context.History is null) return;
        if (!ReferenceEquals(Context.Workbook, workbook) || Context.SheetIndex != sheetIndex || sheet.AutoFilter.Range != range)
        {
            status.Report(texts["filter.popup.changed"], NotificationSeverity.Warning);
            return;
        }
        if (Refused(sheet)) return;

        if (choice.SortDescending is { } descending)
        {
            if (sortGate.Refuses(workbook, sheet, range, sheet.AutoFilter.HasHeader)) return;

            sorter.Sort(sheet, range, [new SortKey(columnOffset, !descending)], sheet.AutoFilter.HasHeader, Context.History, texts["history.ledger.sort"]);
            if (sheet.AutoFilter.IsActive) ApplyFilters(sheet);
            Context.RequestRefresh();
            return;
        }

        var before = sheet.AutoFilter.Save();
        sheet.AutoFilter.Set(Filter(columnOffset, choice));

        Record(sheet, before);
        ApplyFilters(sheet);
    }

    private ColumnFilter Filter(int columnOffset, FilterChoice choice) => new(columnOffset)
    {
        AllowedValues = choice.AllowedValues,
        Criteria = choice.Criteria,
        SecondCriteria = choice.SecondCriteria,
        Join = choice.Join,
        IncludeBlanks = choice.IncludeBlanks,
        Color = choice.Color,
        Period = choice.Period,
        Top = choice.Top,
        Average = choice.Average,
    };

    private void Record(Worksheet sheet, AutoFilterMemento before)
    {
        var after = sheet.AutoFilter.Save();
        Context.History?.Push(new PulseOffice.Document.Commands.DelegateAction(
            texts["command.ledger.data.autoFilter.title"],
            redo: () => Reapply(sheet, after),
            undo: () => Reapply(sheet, before)));
    }

    private void Reapply(Worksheet sheet, AutoFilterMemento state)
    {
        sheet.AutoFilter.Restore(state);
        if (sheet.AutoFilter.IsActive) ApplyFilters(sheet);
        else rangeFilters.Refresh(Context, sheet);
    }

    private void Toggle()
    {
        if (Context.Workbook is not { } workbook) return;

        var sheet = workbook.Sheets[Context.SheetIndex];
        if (Refused(sheet)) return;
        var before = sheet.AutoFilter.Save();

        if (sheet.AutoFilter.IsActive)
        {
            sheet.AutoFilter.Deactivate();
            rangeFilters.Refresh(Context, sheet);
            status.Report(texts["status.filter.off"]);
        }
        else
        {
            var range = Context.Selection.IsSingleCell
                ? regions.CurrentRegion(sheet, Context.Selection.Start)
                : Context.Selection;

            if (range.IsSingleCell)
            {
                status.Report(texts["status.filter.noData"], NotificationSeverity.Warning);
                return;
            }

            sheet.AutoFilter.Activate(range);
            status.Report(texts.Format("status.filter.on", range.ToString()));
        }

        Record(sheet, before);
        Context.RequestRefresh();
    }

    private void ApplyFilters(Worksheet sheet)
    {
        if (sheet.AutoFilter.Range is null) return;

        status.Report(texts.Format("status.filter.rows", rangeFilters.Refresh(Context, sheet)));
    }
}

public sealed record FilterMenuRequest(int Column, Avalonia.Controls.Control Host, Avalonia.Rect Anchor);
