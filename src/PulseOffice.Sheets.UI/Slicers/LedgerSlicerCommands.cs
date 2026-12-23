using PulseOffice.Document.Commands;
using PulseOffice.Document.Slicers;
using PulseOffice.Localization;
using PulseOffice.Sheets.UI.DataDialogs;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Forms;
using PulseOffice.UI.Controls.Lists;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Popovers;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Slicers;

namespace PulseOffice.Sheets.UI.Slicers;

public sealed class LedgerSlicerCommands(
    IActiveSheetContext context,
    ILedgerSlicerActions actions,
    IPopoverService popovers,
    IStatusBarService status,
    ITextCatalog texts,
    ISidePanelHost panel,
    LedgerDialogKit kit,
    ISlicerStyles styles) : LedgerCommandSet(context)
{
    public const string OptionsPageKey = "slicerOptions";

    private string? _shown;
    private UndoStack? _watched;

    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        Slicing("ledger.slicer.insert", ct => InsertAsync(timeline: false, ct)) with
        {
            Surface = CommandSurface.Common | CommandSurface.ContextMenu,
            EnabledWhen = _ => HasSource(tables: true),
            UnavailableReasonKeyWhen = _ => HasSource(tables: true) ? null : "palette.unavailable.noSlicerSource",
        },
        Slicing("ledger.slicer.insertTimeline", ct => InsertAsync(timeline: true, ct)) with { EnabledWhen = _ => HasSource(tables: false), UnavailableReasonKeyWhen = _ => HasSource(tables: false) ? null : "palette.unavailable.noSlicerSource" },
        Slicing("ledger.slicer.choose", ChooseAsync) with
        {
            Surface = CommandSurface.Common | CommandSurface.ContextMenu,
            EnabledWhen = _ => actions.Selected is not null,
        },
        Slicing("ledger.slicer.clear", _ => Done(Clear())) with
        {
            Surface = CommandSurface.Common | CommandSurface.ContextMenu,
            EnabledWhen = _ => actions.Selected is { Content: DataFilterObject { IsFiltering: true } },
        },
        Slicing("ledger.slicer.multiSelect", _ => Done(ToggleMultiSelect())) with
        {
            EnabledWhen = _ => actions.Selected is { Content: SlicerObject },
            CheckedWhen = _ => actions.Selected is { Content: SlicerObject { MultiSelect: true } },
        },
        Slicing("ledger.slicer.connections", ConnectAsync) with { EnabledWhen = _ => actions.Selected is { Content: DataFilterObject { Target.TableName: null } } },
        Slicing("ledger.slicer.settings", _ =>
        {
            ShowOptions();
            return Task.CompletedTask;
        }) with
        {
            Surface = CommandSurface.Common | CommandSurface.ContextMenu,
            EnabledWhen = _ => actions.Selected is not null,
        },
    ];

    public bool EditSelected()
    {
        if (actions.Selected is null) return false;
        _ = ChooseAsync(CancellationToken.None);
        return true;
    }

    private CommandDefinition Slicing(string id, Func<CancellationToken, Task> execute) => Prototype(id) with
    {
        MenuPath = "data/slicers",
        Surface = CommandSurface.Common,
        RequiredState = DocumentState.DocumentOpen,
        ForbiddenState = DocumentState.ReadOnly,
        Execute = (_, ct) => execute(ct),
    };

    private bool HasSource(bool tables)
    {
        if (Context.Workbook is not { } workbook || Context.SheetIndex < 0 || Context.SheetIndex >= workbook.Sheets.Count) return false;
        if (actions.Selected is { Content: DataFilterObject { Target.PivotIds.Count: > 0 } }) return true;
        if (Context.SelectedObject is not null) return false;
        var sheet = workbook.Sheets[Context.SheetIndex];
        var cursor = Context.Selection.Start;
        return workbook.Pivots.Any(pivot => pivot.DestinationSheet == sheet.Name && pivot.OutputRange is { } output && output.Contains(cursor))
            || tables && (workbook.DatabaseRanges.At(Context.SheetIndex, cursor) is { HasHeader: true } || sheet.AutoFilter is { HasHeader: true, Range: { } filtered } && filtered.Contains(cursor));
    }

    private async Task InsertAsync(bool timeline, CancellationToken ct)
    {
        if (actions.SourceUnderCursor() is not { } source) return;
        var fields = timeline ? source.Fields.Where(field => field.HasDates).ToList() : source.Fields;
        if (fields.Count == 0)
        {
            status.Report(texts[timeline ? "slicer.noDates" : "slicer.noFields"], NotificationSeverity.Warning);
            return;
        }

        var title = timeline ? "command.ledger.slicer.insertTimeline.title" : "command.ledger.slicer.insert.title";
        var labels = fields.Select(field => field.Label).ToList();
        var form = new FormPromptView(texts[timeline ? "slicer.insertTimeline.explanation" : "slicer.insert.explanation"],
            [new ChecklistField("fields", texts["slicer.fields"], labels, labels.Count == 1 ? labels : [])], texts);
        if (await popovers.ShowAsync<Dictionary<string, object>>(form, new DialogOptions { TitleKey = title }, ct).ConfigureAwait(true) is not { } values) return;
        var chosen = Checked(values, "fields");
        Report(actions.Insert(source, [.. fields.Where(field => chosen.Contains(field.Label))], timeline));
    }

    private IReadOnlyCollection<string> Checked(Dictionary<string, object> values, string key) =>
        values.GetValueOrDefault(key) is IEnumerable<string> names ? names.ToHashSet(StringComparer.Ordinal) : new HashSet<string>();

    private async Task ChooseAsync(CancellationToken ct)
    {
        switch (actions.Selected)
        {
            case { Content: SlicerObject slicer } placed:
                var labels = slicer.Items.Select(item => item.Label.Length > 0 ? item.Label : texts["pivot.blank"]).ToList();
                var form = new FormPromptView(texts["slicer.choose.explanation"],
                    [new ChecklistField("items", slicer.Caption.Length > 0 ? slicer.Caption : slicer.Target.FieldName, labels, [.. labels.Where((_, at) => slicer.Items[at].Selected)])], texts);
                if (await popovers.ShowAsync<Dictionary<string, object>>(form, new DialogOptions { TitleKey = "command.ledger.slicer.choose.title" }, ct).ConfigureAwait(true) is not { } values) return;
                var chosen = Checked(values, "items");
                Report(actions.Choose(placed.Id, [.. slicer.Items.Where((_, at) => chosen.Contains(labels[at])).Select(item => item.Key)]));
                return;

            case { Content: TimelineObject timeline } placed:
                var period = new FormPromptView(texts["slicer.period.explanation"],
                [
                    new CalendarField("first", texts["slicer.period.first"], (timeline.SelectedFirst ?? timeline.First).ToDateTime(TimeOnly.MinValue)),
                    new CalendarField("last", texts["slicer.period.last"], (timeline.SelectedLast ?? timeline.Last).ToDateTime(TimeOnly.MinValue)),
                ], texts);
                if (await popovers.ShowAsync<Dictionary<string, object>>(period, new DialogOptions { TitleKey = "command.ledger.slicer.choose.title" }, ct).ConfigureAwait(true) is not { } dates) return;
                if (dates.GetValueOrDefault("first") is not DateTime from || dates.GetValueOrDefault("last") is not DateTime to) return;
                var (low, high) = from <= to ? (from, to) : (to, from);
                Report(actions.ChoosePeriod(placed.Id, DateOnly.FromDateTime(low), DateOnly.FromDateTime(high)));
                return;
        }
    }

    private string? Clear() => actions.Selected switch
    {
        { Content: SlicerObject } placed => actions.Choose(placed.Id, null),
        { Content: TimelineObject } placed => actions.ChoosePeriod(placed.Id, null, null),
        _ => null,
    };

    private string? ToggleMultiSelect() => actions.Selected is { } placed
        ? actions.Change(placed.Id, content => content is SlicerObject slicer ? slicer with { MultiSelect = !slicer.MultiSelect } : content)
        : null;

    private async Task ConnectAsync(CancellationToken ct)
    {
        if (actions.Selected is not { Content: DataFilterObject content } placed || Context.Workbook is not { } workbook) return;
        var candidates = Connectable(workbook, content);
        var labels = candidates.Select(pivot => $"{pivot.Name} ({pivot.DestinationSheet})").ToList();
        var form = new FormPromptView(texts["slicer.connections.explanation"],
            [new ChecklistField("pivots", texts["slicer.connections"], labels, [.. labels.Where((_, at) => content.Target.PivotIds.Contains(candidates[at].Id))])], texts);
        if (await popovers.ShowAsync<Dictionary<string, object>>(form, new DialogOptions { TitleKey = "command.ledger.slicer.connections.title" }, ct).ConfigureAwait(true) is not { } values) return;
        var chosen = Checked(values, "pivots");
        Report(actions.Connect(placed.Id, [.. candidates.Where((_, at) => chosen.Contains(labels[at])).Select(pivot => pivot.Id)]));
    }

    private List<Pivot.PivotDefinition> Connectable(Workbook workbook, DataFilterObject content)
    {
        var home = workbook.Pivots.FirstOrDefault(pivot => content.Target.PivotIds.Contains(pivot.Id));
        return [.. workbook.Pivots.Where(pivot => home is null
            || content.Target.PivotIds.Contains(pivot.Id)
            || !pivot.IsExternal && !home.IsExternal && pivot.SourceRange == home.SourceRange && string.Equals(pivot.SourceSheet, home.SourceSheet, StringComparison.OrdinalIgnoreCase))];
    }

    private void ShowOptions()
    {
        if (actions.Selected is not { } placed) return;
        if (_shown is null) Context.TargetChanged += (_, _) => Retarget();
        _shown = placed.Id;
        Retarget();
        Rebuild();
        panel.Show(OptionsPageKey);
    }

    private void Retarget()
    {
        if (ReferenceEquals(_watched, Context.History)) return;
        if (_watched is not null) _watched.Changed -= OnHistoryChanged;
        _watched = Context.History;
        if (_watched is not null) _watched.Changed += OnHistoryChanged;
        OnHistoryChanged(this, EventArgs.Empty);
    }

    private void OnHistoryChanged(object? sender, EventArgs e)
    {
        if (_shown is null || !panel.Pages.Contains(OptionsPageKey)) return;
        if (Content() is null) panel.Unregister(OptionsPageKey);
        else if (Shown is { } view && !view.Reflects(Content()!)) Rebuild();
    }

    public LedgerSlicerPanel? Shown { get; private set; }

    private DataFilterObject? Content() => Context.Workbook?.Sheets.SelectMany(sheet => sheet.Objects).FirstOrDefault(placed => placed.Id == _shown)?.Content as DataFilterObject;

    private void Rebuild() => panel.Register(new SidePanelPage(OptionsPageKey, () =>
    {
        Shown = Content() is { } content ? new LedgerSlicerPanel(content, kit, styles, change => Report(actions.Change(content.Id, change))) : null;
        return Shown is null ? kit.Note(texts["slicer.gone"]) : new Avalonia.Controls.ScrollViewer
        {
            Content = Shown,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
        };
    }));

    private Task Done(string? problem)
    {
        Report(problem);
        return Task.CompletedTask;
    }

    private void Report(string? problem)
    {
        if (problem is not null) status.Report(problem, NotificationSeverity.Warning);
    }
}
