using PulseOffice.UI.Controls.Notifications;
using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Pivot;
using PulseOffice.Document.Commands;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Sheets.UI;

public sealed class LedgerPivotCommands(
    IActiveSheetContext context,
    IPivotCoordinator pivots,
    IStatusBarService status,
    ITextCatalog texts,
    PulseOffice.Sheets.Engine.Operations.IWorkbookCheckpoints checkpoints,
    DataDialogs.LedgerDialogKit kit,
    IPivotEngine pivotEngine,
    IWorksheetTabPolicy tabs,
    ISidePanelHost panel,
    PulseOffice.UI.Controls.Popovers.IPopoverService popovers,
    IPivotUpdateCost pivotUpdateCost,
    Queries.IPivotSourceRefresher? externalSources = null,
    IPivotSources? pivotSources = null,
    IPivotFormulas? pivotFormulas = null,
    PulseOffice.Sheets.Engine.Operations.ISheetRegions? regions = null,
    IPivotStarterLayout? starter = null,
    PulseOffice.Sheets.Engine.Operations.ISheetRangeReferences? references = null) : LedgerCommandSet(context), IPivotPanelTarget, IPivotPageTarget
{
    public const string FieldsPageKey = "pivotFields";

    private PivotFieldPanel? _shown;
    private UndoStack? _watched;
    private bool _applying;
    private bool _wired;
    private readonly IPivotSources _pivotSources = pivotSources ?? new PivotSources();
    private readonly PulseOffice.Sheets.Engine.Operations.ISheetRangeReferences _references = references ?? new PulseOffice.Sheets.Engine.Operations.SheetRangeReferences();
    private readonly PulseOffice.Sheets.Engine.Operations.ISheetRegions _regions = regions ?? new PulseOffice.Sheets.Engine.Operations.SheetRegions();

    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        Prototype("ledger.data.pivotCreate") with
        {
            MenuPath = "data/pivot",
            Surface = CommandSurface.Common,
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            RequiredSelection = SelectionKind.CellRange | SelectionKind.Cell,
            EnabledWhen = _ => Context.HasTarget,
            Execute = (_, ct) => CreateAsync(ct),
        },

        Prototype("ledger.data.pivotRefresh") with
        {
            MenuPath = "data/pivot",
            Surface = CommandSurface.Advanced,
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.Workbook?.Pivots.Count > 0,
            UnavailableReasonKeyWhen = _ => (Context.Workbook?.Pivots.Count > 0) ? null : "palette.unavailable.noPivot",
            RunsDocumentQueries = true,
            Execute = (_, ct) => RefreshAsync(ct),
        },

        Prototype("ledger.pivot.edit") with
        {
            MenuPath = "data/pivot",
            Surface = CommandSurface.Common | CommandSurface.ContextMenu,
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => PivotUnderCursor() is not null,
            UnavailableReasonKeyWhen = _ => NoPivotUnderCursorReason(),
            Execute = (_, _) => { Edit(); return Task.CompletedTask; },
        },
    ];

    private void Edit()
    {
        if (Context.Workbook is not { } workbook) return;
        if (PivotUnderCursor() is not { } definition)
        {
            status.Report(texts["pivot.edit.notUnderCursor"], NotificationSeverity.Warning);
            return;
        }

        if (workbook.FindSheet(definition.DestinationSheet)?.Protection.IsEnabled == true)
        {
            status.Report(texts["status.protection.locked"], NotificationSeverity.Error, LedgerRemedies.UnprotectSheet);
            return;
        }

        if (_pivotSources.Open(workbook, definition) is null)
        {
            status.Report(texts["pivot.calculated.noSource"], NotificationSeverity.Error);
            return;
        }

        ShowFields(definition.Id);
    }

    public PivotFieldPanel? ShownPanel => _shown;

    public void ShowFields(string pivotId)
    {
        Wire();
        panel.Register(new SidePanelPage(FieldsPageKey, () => BuildPanel(pivotId)));
        panel.Show(FieldsPageKey);
    }

    string? IPivotPanelTarget.Apply(string pivotId, IReadOnlyList<PivotField> fields, PivotTableOptions options)
    {
        if (Context.Workbook is not { } workbook || workbook.Pivots.FirstOrDefault(pivot => pivot.Id == pivotId) is not { } current)
            return texts["pivot.panel.gone"];
        if (workbook.FindSheet(current.DestinationSheet)?.Protection.PermitsPivotTables == false) return texts["status.protection.locked"];

        var updated = options.ApplyTo(current with { Fields = fields });
        if (updated.Fields.SequenceEqual(current.Fields) && updated with { Fields = current.Fields } == current) return null;

        _applying = true;
        try
        {
            var result = Checkpointed(checkpoints, texts["command.ledger.pivot.edit.title"], () => TimedApply(workbook, updated), outcome => outcome.Succeeded);
            Context.RequestRefresh();
            return result.Succeeded ? null : Describe(result.Diagnostics[0]);
        }
        finally
        {
            _applying = false;
        }
    }

    public TimeSpan LastPivotTime { get; private set; }

    private PulseOffice.Foundation.Diagnostics.OperationResult<PulseOffice.Sheets.Addressing.CellRange> TimedApply(Workbook workbook, PivotDefinition updated)
    {
        var started = System.Diagnostics.Stopwatch.GetTimestamp();
        var result = pivots.Apply(workbook, updated, Labels());
        LastPivotTime = System.Diagnostics.Stopwatch.GetElapsedTime(started);
        return result;
    }

    public string? FilterPage(string pivotId, PivotField field, IReadOnlyCollection<string> excluded)
    {
        ArgumentNullException.ThrowIfNull(field);
        if (Context.Workbook is not { } workbook || workbook.Pivots.FirstOrDefault(pivot => pivot.Id == pivotId) is not { } current) return texts["pivot.panel.gone"];
        if (workbook.FindSheet(current.DestinationSheet)?.Protection.PermitsPivotTables == false) return texts["status.protection.locked"];
        if (excluded.ToHashSet(StringComparer.Ordinal).SetEquals(field.ExcludedValues)) return null;

        var updated = current with { Fields = [.. current.Fields.Select(known => known == field ? known with { ExcludedValues = excluded } : known)] };
        var result = Checkpointed(checkpoints, texts["command.ledger.pivot.edit.title"], () => pivots.Apply(workbook, updated, Labels()), outcome => outcome.Succeeded);
        Context.RequestRefresh();
        return result.Succeeded ? null : Describe(result.Diagnostics[0]);
    }

    private Avalonia.Controls.Control BuildPanel(string pivotId)
    {
        _shown = null;
        if (Context.Workbook is not { } workbook
            || workbook.Pivots.FirstOrDefault(pivot => pivot.Id == pivotId) is not { } definition
            || _pivotSources.Open(workbook, definition) is not { } source)
            return kit.Note(texts["pivot.panel.gone"]);

        var model = new PivotLayoutModel(source.Headers, definition);
        _shown = new PivotFieldPanel(pivotId, model, kit, new SourcePivotPreviewer(pivotEngine, source, Labels(), pivotFormulas), this,
            pivotUpdateCost, pivotUpdateCost.StartsDeferred(source.RowCount, source.Headers.Count), SourceReference(workbook, definition));
        return new Avalonia.Controls.ScrollViewer
        {
            Content = _shown,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
        };
    }

    private string? SourceReference(Workbook workbook, PivotDefinition definition) =>
        definition.IsExternal || workbook.FindSheet(definition.SourceSheet) is not { } sheet
            ? null
            : definition.SourceTable is { } table && workbook.DatabaseRanges.Find(table) is { } found ? found.Name
            : _references.Qualify(workbook, workbook.IndexOf(sheet), definition.SourceRange.ToString(), -1);

    string? IPivotPanelTarget.ChangeSource(string pivotId, string reference)
    {
        if (Context.Workbook is not { } workbook || workbook.Pivots.FirstOrDefault(pivot => pivot.Id == pivotId) is not { } current)
            return texts["pivot.panel.gone"];
        if (workbook.FindSheet(current.DestinationSheet)?.Protection.PermitsPivotTables == false) return texts["status.protection.locked"];
        var home = workbook.FindSheet(current.SourceSheet) is { } homeSheet ? workbook.IndexOf(homeSheet) : Context.SheetIndex;
        var named = workbook.DatabaseRanges.Find(reference.Trim()) is { HasHeader: true } table && table.SheetIndex >= 0 && table.SheetIndex < workbook.Sheets.Count ? table : null;
        (int SheetIndex, CellRange Range)? parsed = named is not null ? (named.SheetIndex, named.RangeWithoutTotals)
            : _references.Parse(workbook, reference, home) is { } typed ? (typed.SheetIndex, typed.Range) : null;
        if (current.IsExternal || parsed is not { } chosen || chosen.Range.End.Row <= chosen.Range.Start.Row)
            return texts["pivot.panel.badSource"];

        var sheet = workbook.Sheets[chosen.SheetIndex];
        var headers = new RangePivotSource(sheet, chosen.Range).Headers;
        var oldHeaders = _pivotSources.Open(workbook, current)?.Headers ?? [];
        var fields = current.Fields
            .Select(field => field.IsCalculated ? field : Remapped(field, oldHeaders, headers))
            .OfType<PivotField>()
            .ToList();
        var updated = current with { SourceSheet = sheet.Name, SourceRange = chosen.Range, SourceTable = named?.Name, Fields = fields };
        if (!updated.IsValid) return texts["pivot.needValue"];

        _applying = true;
        try
        {
            var result = Checkpointed(checkpoints, texts["command.ledger.pivot.edit.title"], () => pivots.Apply(workbook, updated, Labels()), outcome => outcome.Succeeded);
            Context.RequestRefresh();
            if (!result.Succeeded) return Describe(result.Diagnostics[0]);
        }
        finally
        {
            _applying = false;
        }

        ShowFields(pivotId);
        return null;
    }

    private PivotField? Remapped(PivotField field, IReadOnlyList<string> oldHeaders, IReadOnlyList<string> headers)
    {
        var name = field.SourceColumnIndex >= 0 && field.SourceColumnIndex < oldHeaders.Count ? oldHeaders[field.SourceColumnIndex] : field.SourceName;
        var index = headers.ToList().FindIndex(header => string.Equals(header, name, StringComparison.CurrentCultureIgnoreCase));
        return index < 0 ? null : field with { SourceColumnIndex = index, SourceName = headers[index] };
    }

    private void Wire()
    {
        if (_wired) return;
        _wired = true;
        Context.TargetChanged += (_, _) => Retarget();
        Retarget();
    }

    private void Retarget()
    {
        if (_watched is not null) _watched.Changed -= OnHistoryChanged;
        _watched = Context.History;
        if (_watched is not null) _watched.Changed += OnHistoryChanged;
        if (_shown is null) return;
        if (Context.Workbook is { } workbook
            && workbook.Pivots.FirstOrDefault(pivot => pivot.Id == _shown.PivotId) is { } shown
            && Context.SheetIndex < workbook.Sheets.Count
            && workbook.Sheets[Context.SheetIndex].Name == shown.DestinationSheet) return;
        _shown = null;
        panel.Unregister(FieldsPageKey);
    }

    private void OnHistoryChanged(object? sender, EventArgs e)
    {
        if (_applying || _shown is not { } shown || shown.Pending) return;
        if (Context.Workbook?.Pivots.FirstOrDefault(pivot => pivot.Id == shown.PivotId) is not { } current)
        {
            _shown = null;
            panel.Unregister(FieldsPageKey);
            return;
        }

        if (current.Fields.SequenceEqual(shown.Model.Fields()) && PivotTableOptions.Of(current) == shown.Model.Options) return;
        if (panel.IsOpen && panel.Pages.Contains(FieldsPageKey)) ShowFields(shown.PivotId);
    }

    private async Task RefreshAsync(CancellationToken ct)
    {
        if (Context.Workbook is not { } workbook) return;
        if (Locked(workbook)) return;

        var fetch = externalSources?.HasExternal(workbook) == true
            ? await externalSources.FetchAsync(workbook, ct).ConfigureAwait(true)
            : null;
        if (Locked(workbook)) return;

        var result = Checkpointed(checkpoints, texts["command.ledger.data.pivotRefresh.title"], () =>
        {
            if (fetch is not null) externalSources!.Apply(workbook, fetch);
            return pivots.RefreshAll(workbook, Labels());
        }, outcome => outcome.Succeeded);

        var problem = result.Succeeded ? fetch?.Failures.FirstOrDefault() : result.Diagnostics[0];
        if (problem is not null)
            status.Report(Describe(problem), result.Succeeded ? NotificationSeverity.Warning : NotificationSeverity.Error);
        else if (fetch is { Refreshed: > 0 } read)
            status.Report(texts.Format("status.pivot.refreshedExternal", result.Value, read.Refreshed), NotificationSeverity.Success);
        else
            status.Report(texts.Format("status.pivot.refreshed", result.Value));

        Context.RequestRefresh();
    }

    private bool Locked(Workbook workbook)
    {
        if (!workbook.Pivots.Any(pivot => workbook.FindSheet(pivot.DestinationSheet)?.Protection.IsEnabled == true)) return false;
        status.Report(texts["status.protection.locked"], NotificationSeverity.Error, LedgerRemedies.UnprotectSheet);
        return true;
    }

    private PivotLabels Labels() => new LedgerPivotLabels(texts).Create();

    private string Describe(PulseOffice.Foundation.Diagnostics.Diagnostic diagnostic) =>
        texts.Format($"pivot.diagnostic.{diagnostic.Code}", diagnostic.Location ?? string.Empty);

    private async Task CreateAsync(CancellationToken ct)
    {
        if (Context.Workbook is not { } workbook) return;
        if (RefuseStructureChange(status, texts)) return;

        var sheet = workbook.Sheets[Context.SheetIndex];
        var range = SourceRange(sheet);

        if (range is null)
        {
            status.Report(texts["status.pivot.noData"], NotificationSeverity.Warning);
            return;
        }

        var form = new FormPromptView(texts["pivot.create.explanation"],
            [new TextField("sheet", texts["pivot.destination"], UniqueSheetName(workbook))], texts);
        var values = await popovers.ShowAsync<Dictionary<string, object>>(
            form, new DialogOptions { TitleKey = "dialog.pivot.title" }, ct).ConfigureAwait(true);

        if (values is null || !ReferenceEquals(Context.Workbook, workbook) || workbook.IndexOf(sheet) < 0) return;
        if (RefuseStructureChange(status, texts)) return;

        var destination = (values.GetValueOrDefault("sheet") as string ?? string.Empty).Trim();
        if (!tabs.NameAllowed(destination))
        {
            status.Report(texts.Format("status.pivot.badSheetName", destination), NotificationSeverity.Error);
            return;
        }

        if (workbook.FindSheet(destination) is not null)
        {
            status.Report(texts.Format("status.pivot.sheetTaken", destination), NotificationSeverity.Error);
            return;
        }

        CreateInPanel(workbook, sheet, range.Value, new RangePivotSource(sheet, range.Value), destination);
    }

    private void CreateInPanel(Workbook workbook, Worksheet sheet, CellRange range, IPivotSource source, string destinationSheet)
    {
        var previewer = new SourcePivotPreviewer(pivotEngine, source, Labels(), pivotFormulas);
        var model = new PivotLayoutModel(source.Headers);
        (starter ?? new PivotStarterLayout()).Seed(model, previewer.IsNumeric, previewer.IsDate);
        if (Place(workbook, sheet, range, destinationSheet, model.Fields()) is { } id) ShowFields(id);
    }

    private string? Place(Workbook workbook, Worksheet sheet, CellRange range, string destinationSheet, IReadOnlyList<PivotField> fields)
    {
        var definition = new PivotDefinition
        {
            Id = Guid.NewGuid().ToString("N"),
            Name = destinationSheet,
            SourceSheet = sheet.Name,
            SourceRange = range,
            SourceTable = workbook.DatabaseRanges.All.FirstOrDefault(table => table.SheetIndex == workbook.IndexOf(sheet) && table.HasHeader && table.RangeWithoutTotals == range)?.Name,
            DestinationSheet = destinationSheet,
            Destination = CellAddress.First,
            Fields = fields,
        };

        var result = Checkpointed(checkpoints, texts["command.ledger.data.pivotCreate.title"], () => pivots.Apply(workbook, definition, Labels()), outcome => outcome.Succeeded);

        status.Report(result.Succeeded
            ? texts.Format("status.pivot.created", destinationSheet)
            : Describe(result.Diagnostics[0]), result.Succeeded ? NotificationSeverity.Success : NotificationSeverity.Error);

        if (result.Succeeded && workbook.Sheets.ToList().FindIndex(target => target.Name == destinationSheet) is var destination and >= 0)
        {
            Context.SelectSheet(destination);
            Context.SelectRange(CellRange.Single(definition.Destination));
        }

        Context.RequestRefresh();
        return result.Succeeded ? definition.Id : null;
    }

    private CellRange? SourceRange(Worksheet sheet)
    {
        var selection = Context.Selection;
        if (selection.Start == selection.End && Context.Workbook?.DatabaseRanges.At(Context.SheetIndex, selection.Start) is { HasHeader: true } table)
            return table.RangeWithoutTotals;

        return selection.Start == selection.End
            ? BoundedToUsed(sheet, _regions.CurrentRegion(sheet, selection.Start))
            : BoundedToUsed(sheet, selection);
    }

    private string UniqueSheetName(Workbook workbook)
    {
        var title = texts["ribbon.pivot"];
        var stem = title.Contains(' ', StringComparison.Ordinal) ? title + " " : title;
        var index = 1;

        while (workbook.FindSheet($"{stem}{index}") is not null) index++;

        return $"{stem}{index}";
    }
}
