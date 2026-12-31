using PulseOffice.UI.Controls.Notifications;
using PulseOffice.Foundation.Modules;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Charts;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Formatting;
using PulseOffice.Sheets.Values;
using PulseOffice.Sheets.Styling;
using PulseOffice.Localization;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls;
using PulseOffice.Drawing.Assets;
using PulseOffice.Platform;
using PulseOffice.UI.Controls.Search;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Shapes;
using PulseOffice.Drawing.Shapes;

namespace PulseOffice.Sheets.UI;

public sealed class LedgerChartCommands(
    ISheetFormattingService formatting,
    IActiveSheetContext context,
    IStatusBarService status,
    ISheetImageInsertion insertion,
    PulseOffice.UI.Controls.Charts.IChartPicker charts,
    IChartSettingsMapper chartSettings,
    IChartDataExtractor chartData,
    ITextCatalog texts,
    PulseOffice.UI.Controls.Formatting.IFormatPanelOpener format,
    PulseOffice.UI.Controls.Formatting.IChartPartFocus parts,
    PulseOffice.Sheets.Formatting.ISpreadsheetLocale? locale = null,
    IChartSelectionShape? selectionShape = null,
    IChartSourceLayout? sourceLayout = null,
    Pivot.IPivotCoordinator? pivots = null,
    ISheetAreaExtract? extract = null,
    IChartSourceReferences? sourceReferences = null,
    PulseOffice.Sheets.Styling.IWorkbookTheme? themes = null) : LedgerCommandSet(context)
{
    private readonly PulseOffice.Sheets.Styling.IWorkbookTheme _themes = themes ?? new PulseOffice.Sheets.Styling.WorkbookTheme();
    private readonly ISheetAreaExtract _extract = extract ?? new SheetAreaExtract(new SheetClipboard());
    private readonly IChartSourceReferences _sourceReferences = sourceReferences ?? new ChartSourceReferences();
    private readonly IChartSourceLayout _sourceLayout = sourceLayout ?? new ChartSourceLayout();
    private readonly IChartSelectionShape _selectionShape = selectionShape ?? new ChartSelectionShape();
    private readonly PulseOffice.Sheets.Formatting.ISpreadsheetLocale _locale = locale ?? new PulseOffice.Sheets.Formatting.SystemSpreadsheetLocale();

    public IEnumerable<CommandDefinition> GetCommands() => ChartCommands();

    private IEnumerable<CommandDefinition> ChartCommands() =>
    [
        Chart("ledger.chart.column", ChartType.Column),
        Chart("ledger.chart.bar", ChartType.Bar),
        Chart("ledger.chart.line", ChartType.Line),
        Chart("ledger.chart.area", ChartType.Area),
        Chart("ledger.chart.pie", ChartType.Pie),
        Chart("ledger.chart.doughnut", ChartType.Doughnut),

        Prototype("ledger.chart.gallery") with
        {
            IconKey = "ledger.chart.gallery",
            MenuPath = "insert/chart",
            Surface = CommandSurface.Common,
            RequiredSelection = SelectionKind.CellRange | SelectionKind.PivotTable,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => formatting.CanFormat,
            Execute = (_, ct) => InsertFromChartGalleryAsync(ct),
        },

        Prototype("ledger.chart.edit") with
        {
            MenuPath = "insert/chart",
            ContextPaths = ["sheetobject/chart"],
            Surface = CommandSurface.Advanced | CommandSurface.ContextMenu,
            RequiredState = DocumentState.DocumentOpen | DocumentState.ObjectSelected,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.SelectedObject?.Content is ChartDefinition,
            UnavailableReasonKeyWhen = _ => (Context.SelectedObject?.Content is ChartDefinition) ? null : "palette.unavailable.needsChart",
            Execute = (_, _) => { EditChart(); return Task.CompletedTask; },
        },

        Prototype("ledger.chart.moveToNewSheet") with
        {
            MenuPath = "insert/chart",
            ContextPaths = ["sheetobject/chart"],
            Surface = CommandSurface.Advanced | CommandSurface.ContextMenu,
            RequiredState = DocumentState.DocumentOpen | DocumentState.ObjectSelected,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.SelectedObject?.Content is ChartDefinition,
            UnavailableReasonKeyWhen = _ => (Context.SelectedObject?.Content is ChartDefinition) ? null : "palette.unavailable.needsChart",
            Execute = (_, _) =>
            {
                MoveChartToNewSheet();
                return Task.CompletedTask;
            },
        },

        Prototype("ledger.chart.delete") with
        {
            Irreversible = true,
            MenuPath = "insert/chart",
            Surface = CommandSurface.Advanced,
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.Workbook is { } workbook && ChartsToDelete(workbook.Sheets[Context.SheetIndex]).Count > 0,
            Execute = (_, _) =>
            {
                if (Context.Workbook is not { } workbook) return Task.CompletedTask;

                var sheet = workbook.Sheets[Context.SheetIndex];
                var removed = ChartsToDelete(sheet);

                if (removed.Count == 0) return Task.CompletedTask;
                if (sheet.Protection.IsEnabled)
                {
                    status.Report(texts["status.protection.objects"], NotificationSeverity.Error, LedgerRemedies.UnprotectSheet);
                    return Task.CompletedTask;
                }

                var description = texts["command.ledger.chart.delete.title"];
                using var transaction = Context.History?.BeginTransaction(description);

                foreach (var placed in removed)
                {
                    sheet.Objects.Remove(placed);

                    Context.History?.Push(new Document.Commands.DelegateAction(
                        description,
                        redo: () => sheet.Objects.Remove(placed),
                        undo: () => sheet.Objects.Add(placed)));
                }

                if (Context.SelectedObject is { } selected && removed.Contains(selected)) Context.SelectObject(null);
                Context.RequestRefresh();
                return Task.CompletedTask;
            },
        },
    ];

    private List<PlacedObject> ChartsToDelete(Worksheet sheet)
    {
        if (Context.SelectedObject is { Content: ChartDefinition } selected)
            return sheet.Objects.Contains(selected) ? [selected] : [];
        var areas = Context.Areas;
        return [.. sheet.Objects.Where(placed => placed.Content is ChartDefinition && areas.Any(area => area.Contains(placed.Anchor)))];
    }

    private CommandDefinition Chart(string id, ChartType type) =>
    Prototype(id) with
    {
        MenuPath = "insert/chart",
        Surface = CommandSurface.Common,
        RequiredState = DocumentState.DocumentOpen,
        RequiredSelection = SelectionKind.CellRange | SelectionKind.PivotTable,
        ForbiddenState = DocumentState.ReadOnly,
        EnabledWhen = _ => formatting.CanFormat,
        Execute = (_, _) =>
        {
            InsertDefaultChart(type);
            return Task.CompletedTask;
        },
    };

    private void InsertDefaultChart(ChartType type)
    {
        if (Draft(type) is not { } draft || Context.Workbook is not { } workbook) return;
        var named = chartData.Extract(workbook, draft) is { Series: [{ Name: { Length: > 0 } name }] } && name != texts.Format("chart.series.fallback", 1) && name != new CanonicalSeriesNames().Fallback(1) ? name : null;
        InsertChart(draft with { ChartTitle = named });
    }

    private ChartDefinition? PivotDraft(ChartType type)
    {
        if (Context.Workbook is not { } workbook) return null;
        var sheet = workbook.Sheets[Context.SheetIndex].Name;
        if (workbook.Pivots.FirstOrDefault(pivot => pivot.DestinationSheet == sheet && pivot.OutputRange is { } output && output.Contains(Context.Selection.Start))
            is not { OutputRange: { } range } chosen) return null;
        var format = workbook.Sheets.SelectMany(each => each.Objects)
            .Select(item => item.Content is ChartDefinition { PivotSource: { } link } ? link.FormatId + 1 : 0)
            .DefaultIfEmpty(0).Max();
        var draft = new ChartDefinition
        {
            Id = Guid.NewGuid().ToString("N"),
            Type = type,
            SourceSheet = chosen.DestinationSheet,
            SourceRange = range.ToString(),
            PivotSource = new ChartPivotSource(chosen.Name) { FormatId = format },
        };
        return pivots?.LinkChart(workbook, chosen, draft) ?? draft;
    }

    private ChartDefinition? Draft(ChartType type)
    {
        if (Context.Workbook is not { } workbook) return null;
        if (PivotDraft(type) is { } pivotChart) return pivotChart;

        var sheet = workbook.Sheets[Context.SheetIndex];
        if (HasSeveralAreas) return AreasDraft(workbook, sheet, type);
        var layout = _selectionShape.Detect(sheet, Context.Selection).For(type);

        var draft = new ChartDefinition
        {
            Id = Guid.NewGuid().ToString("N"),
            Type = type,
            SourceSheet = sheet.Name,
            SourceRange = layout.Range.ToString(),
            Legend = layout.Legend(type),
            FirstRowIsHeader = layout.FirstRowIsHeader,
            FirstColumnIsCategory = layout.FirstColumnIsCategory,
            SeriesInColumns = layout.SeriesInColumns,
        };
        return layout.LabelLanes > 0
            ? draft with { SeriesSources = [.. _sourceLayout.Expand(draft).Skip(layout.LabelLanes)] }
            : draft;
    }

    private ChartDefinition? AreasDraft(Workbook workbook, Worksheet sheet, ChartType type)
    {
        if (Geometry.Aligned(Context.Areas) is not { } aligned)
        {
            status.Report(texts["status.areas.refused"], NotificationSeverity.Warning);
            return null;
        }

        var together = _extract.Extract(workbook, sheet, aligned);
        var layout = _selectionShape.Detect(together.Sheet, together.Range).For(type);
        var draft = new ChartDefinition
        {
            Id = Guid.NewGuid().ToString("N"),
            Type = type,
            SourceSheet = sheet.Name,
            SourceRange = layout.Range.ToString(),
            Legend = layout.Legend(type),
            FirstRowIsHeader = layout.FirstRowIsHeader,
            FirstColumnIsCategory = layout.FirstColumnIsCategory,
            SeriesInColumns = layout.SeriesInColumns,
        };

        string? Original(string? reference) => _sourceReferences.Read(reference) is { } read
            ? _sourceReferences.Write([.. aligned.Origins(read.Range).Select(area => new ChartSourceReference(sheet.Name, area))])
            : null;

        return draft with
        {
            SourceRange = CellRange.Enclosing([.. Context.Areas]).ToString(),
            SeriesSources = [.. _sourceLayout.Expand(draft).Skip(layout.LabelLanes)
                .Select(source => new ChartSeriesSource(Original(source.Name), Original(source.Values), Original(source.Categories)))],
        };
    }

    private ChartDefinition Retyped(ChartDefinition draft, ChartDefinition chosen) =>
        Draft(chosen.Type) is { } retyped
            ? chosen with { FirstColumnIsCategory = retyped.FirstColumnIsCategory, Legend = chosen.Legend == draft.Legend ? retyped.Legend : chosen.Legend }
            : chosen;

    private void InsertChart(ChartDefinition definition)
    {
        var range = CellRange.TryParseA1(definition.SourceRange, out var source) ? source : Context.Selection;

        insertion.Insert(new PlacedObject
        {
            Id = definition.Id,
            Content = definition,
            Anchor = Cascaded(new CellAddress(range.Start.Row, Math.Min(range.End.Column + 2, CellAddress.MaxColumns - 1))),
        }, texts.Format("history.chart.insert", definition.ChartTitle ?? texts[$"chart.type.{Lower(definition.Type.ToString())}"]));
    }

    private CellAddress Cascaded(CellAddress anchor)
    {
        if (Context.Workbook is not { } workbook || Context.SheetIndex < 0 || Context.SheetIndex >= workbook.Sheets.Count) return anchor;

        var taken = workbook.Sheets[Context.SheetIndex].Objects.Select(placed => placed.Anchor).ToHashSet();
        while (taken.Contains(anchor) && anchor.Row + 2 < CellAddress.MaxRows && anchor.Column + 1 < CellAddress.MaxColumns)
            anchor = new CellAddress(anchor.Row + 2, anchor.Column + 1);
        return anchor;
    }

    public void EditSelectedChart() => EditChart();

    private async Task InsertFromChartGalleryAsync(CancellationToken ct)
    {
        if (Context.Workbook is not { } workbook) return;
        if (Draft(ChartType.Column) is not { } draft) return;

        var choice = await charts.ChooseAsync(new PulseOffice.UI.Controls.Charts.ChartPickerRequest
        {
            Settings = chartSettings.From(draft) with { SourceRange = null },
            Culture = _locale.Culture,
            Palette = _themes.Of(workbook) is { IsNeutral: false } theme ? new ChartColourSet(theme.Accents) : null,
            Data = settings => chartData.Extract(workbook, Retyped(draft, chartSettings.Apply(draft, settings))),
        }, ct).ConfigureAwait(true);

        if (choice is null) return;

        InsertChart(Retyped(draft, chartSettings.Apply(draft, choice)));
    }

    private void EditChart()
    {
        if (Context.Workbook is not { } workbook) return;
        if (Context.SelectedObject is not { Content: ChartDefinition }) return;
        if (RefusesObjects(workbook.Sheets[Context.SheetIndex])) return;

        format.Open(parts.Take() ?? PulseOffice.UI.Controls.Formatting.ChartPartFocus.TypeSection);
    }

    private void MoveChartToNewSheet()
    {
        if (Context.Workbook is not { } workbook) return;
        if (Context.SelectedObject is not { Content: ChartDefinition } placed) return;
        var origin = workbook.Sheets[Context.SheetIndex];
        if (RefusesObjects(origin) || !origin.Objects.Contains(placed)) return;

        var originIndex = Context.SheetIndex;
        var index = originIndex + 1;
        var target = new Worksheet(workbook.UniqueSheetName(texts["chart.sheetName"])) { RightToLeft = texts.IsRightToLeft };
        var moved = placed with { Anchor = CellAddress.First, OffsetX = default, OffsetY = default };

        void Forward()
        {
            origin.Objects.Remove(placed);
            workbook.InsertSheet(target, index);
            target.Objects.Add(moved);
            Context.SelectSheet(index);
            Context.RequestRefresh();
        }

        void Backward()
        {
            target.Objects.Remove(moved);
            workbook.RemoveSheet(target);
            origin.Objects.Add(placed);
            Context.SelectSheet(originIndex);
            Context.RequestRefresh();
        }

        Forward();
        Context.History?.Push(new Document.Commands.DelegateAction(texts["command.ledger.chart.moveToNewSheet.title"], redo: Forward, undo: Backward));
    }

    private bool RefusesObjects(Worksheet sheet)
    {
        if (!sheet.Protection.IsEnabled) return false;
        status.Report(texts["status.protection.objects"], NotificationSeverity.Error, LedgerRemedies.UnprotectSheet);
        return true;
    }

    private static string Lower(string name) =>
        string.Create(System.Globalization.CultureInfo.InvariantCulture,
            $"{char.ToLowerInvariant(name[0])}{name[1..]}");
}
