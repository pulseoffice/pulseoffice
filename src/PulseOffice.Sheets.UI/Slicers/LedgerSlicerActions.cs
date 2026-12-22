using PulseOffice.Document.Commands;
using PulseOffice.Document.Slicers;
using PulseOffice.Foundation.Diagnostics;
using PulseOffice.Foundation.Units;
using PulseOffice.Localization;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Pivot;
using PulseOffice.Sheets.Pivot.Slicers;

namespace PulseOffice.Sheets.UI.Slicers;

public sealed record SlicerSource(string Name, IReadOnlyList<string> PivotIds, string? TableName, IReadOnlyList<SlicerSourceField> Fields);

public sealed record SlicerSourceField(string Label, SlicerTarget Target, bool HasDates);

public interface ILedgerSlicerActions
{
    PlacedObject? Selected { get; }

    SlicerSource? SourceUnderCursor();

    SlicerSource? SourceNamed(string name);

    string? Insert(SlicerSource source, IReadOnlyList<SlicerSourceField> fields, bool timeline, CellAddress? anchor = null);

    string? Choose(string objectId, IReadOnlyCollection<string>? keys);

    string? ChoosePeriod(string objectId, DateOnly? first, DateOnly? last);

    string? Change(string objectId, Func<DataFilterObject, DataFilterObject> change);

    string? Connect(string objectId, IReadOnlyList<string> pivotIds);

    void Scroll(string objectId, Func<DataFilterObject, DataFilterObject> change);

    void Follow(Workbook workbook);
}

public sealed class LedgerSlicerActions(
    IActiveSheetContext context,
    ISlicerFiltering filtering,
    ISlicerFollower follower,
    ISlicerTables tables,
    ISlicerFields fields,
    ISlicerItems items,
    IPivotSources sources,
    IWorkbookCheckpoints checkpoints,
    ISheetRangeFilters rangeFilters,
    ISheetRegions regions,
    ISlicerPlacement placement,
    ITextCatalog texts) : LedgerCommandSet(context), ILedgerSlicerActions
{
    private PivotLabels Labels => new LedgerPivotLabels(texts).Create();

    public PlacedObject? Selected => Context.SelectedObject is { Content: DataFilterObject } placed ? placed : null;

    public SlicerSource? SourceUnderCursor()
    {
        if (Context.Workbook is not { } workbook || Context.SheetIndex < 0 || Context.SheetIndex >= workbook.Sheets.Count) return null;
        var sheet = workbook.Sheets[Context.SheetIndex];
        var cursor = Context.Selection.Start;
        if (Selected is { Content: DataFilterObject { Target.PivotIds: [var first, ..] } }) return OfPivot(workbook, workbook.Pivots.FirstOrDefault(pivot => pivot.Id == first));
        if (workbook.Pivots.FirstOrDefault(pivot => pivot.DestinationSheet == sheet.Name && pivot.OutputRange is { } output && output.Contains(cursor)) is { } under) return OfPivot(workbook, under);
        if (workbook.DatabaseRanges.At(Context.SheetIndex, cursor) is { HasHeader: true } table) return OfTable(sheet, table.Name, table.RangeWithoutTotals);
        if (sheet.AutoFilter is { HasHeader: true, Range: { } filtered } && filtered.Contains(cursor)) return OfTable(sheet, null, filtered);
        return null;
    }

    public SlicerSource? SourceNamed(string name)
    {
        if (Context.Workbook is not { } workbook) return null;
        if (workbook.Pivots.FirstOrDefault(pivot => string.Equals(pivot.Name, name, StringComparison.CurrentCultureIgnoreCase)) is { } pivot) return OfPivot(workbook, pivot);
        return workbook.DatabaseRanges.Find(name) is { HasHeader: true } table && table.SheetIndex >= 0 && table.SheetIndex < workbook.Sheets.Count
            ? OfTable(workbook.Sheets[table.SheetIndex], table.Name, table.RangeWithoutTotals)
            : null;
    }

    private SlicerSource? OfPivot(Workbook workbook, PivotDefinition? pivot)
    {
        if (pivot is null || sources.Open(workbook, pivot) is not { } source) return null;
        IReadOnlyList<string> ids = [pivot.Id];
        var levels = pivot.Fields.Where(field => field is { IsCalculated: false, IsGrouped: true } && field.Area != PivotArea.Value)
            .Select(field => new SlicerSourceField(field.Label, new SlicerTarget { FieldName = field.SourceName, Level = fields.LevelOf(field), PivotIds = ids }, false));
        var plain = source.Headers.Distinct(StringComparer.Ordinal)
            .Select(header => new SlicerTarget { FieldName = header, PivotIds = ids })
            .Select(target => new SlicerSourceField(target.FieldName, target, HasDates(workbook, pivot, source, target)));
        return new SlicerSource(pivot.Name, ids, null, [.. plain, .. levels.Where(level => level.Label != level.Target.FieldName || !source.Headers.Contains(level.Label))]);
    }

    private bool HasDates(Workbook workbook, PivotDefinition pivot, IPivotSource source, SlicerTarget target)
    {
        if (pivot.IsExternal) return items.DatesOf(workbook, target) is not null;
        if (workbook.FindSheet(pivot.SourceSheet) is not { } sheet || source.Headers.ToList().IndexOf(target.FieldName) is not (var column and >= 0)) return false;
        for (var row = pivot.SourceRange.Start.Row + 1; row <= Math.Min(pivot.SourceRange.End.Row, sheet.LastUsedRow); row++)
        {
            var address = new CellAddress(row, pivot.SourceRange.Start.Column + column);
            if (sheet.GetValue(address).IsEmpty) continue;
            var format = workbook.NumberFormats.Get(workbook.Styles.Get(sheet.StyleIdAt(address)).NumberFormatId);
            return format.Sections.Any(section => section.ValueKind == Formatting.FormatValueKind.DateTime) && items.DatesOf(workbook, target) is not null;
        }
        return false;
    }

    private SlicerSource OfTable(Worksheet sheet, string? name, CellRange range) =>
        new(name ?? string.Empty, [], name ?? string.Empty,
            [.. Enumerable.Range(range.Start.Column, range.ColumnCount)
                .Select(column => sheet.GetValue(new CellAddress(range.Start.Row, column)).ToString())
                .Where(header => header.Length > 0).Distinct(StringComparer.Ordinal)
                .Select(header => new SlicerSourceField(header, new SlicerTarget { FieldName = header, TableName = name ?? string.Empty }, false))]);

    public string? Insert(SlicerSource source, IReadOnlyList<SlicerSourceField> chosen, bool timeline, CellAddress? at = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(chosen);
        if (Context.Workbook is not { } workbook || chosen.Count == 0) return null;
        var sheet = workbook.Sheets[Context.SheetIndex];
        if (sheet.Protection.IsEnabled) return texts["status.protection.locked"];

        var inserted = new List<PlacedObject>();
        Scoped(workbook, [sheet], texts[timeline ? "command.ledger.slicer.insertTimeline.title" : "command.ledger.slicer.insert.title"], () =>
        {
            var table = source.TableName is { Length: 0 } ? DefineTable(workbook, sheet) : source.TableName;
            var names = workbook.Sheets.SelectMany(known => known.Objects).Select(placed => placed.Content.Name).OfType<string>().ToHashSet(StringComparer.CurrentCultureIgnoreCase);
            var anchor = at ?? AnchorBeside(workbook, sheet, source);
            foreach (var field in chosen)
            {
                var id = Guid.NewGuid().ToString("N");
                var name = Unique(field.Label, names);
                var target = field.Target with { TableName = table };
                DataFilterObject content = timeline
                    ? new TimelineObject { Id = id, Name = name, Caption = field.Label, StyleName = TimelineObject.DefaultStyle, NaturalSize = TimelineObject.StandardSize, Target = target }
                    : new SlicerObject { Id = id, Name = name, Caption = field.Label, StyleName = SlicerObject.DefaultStyle, NaturalSize = SlicerObject.StandardSize, Target = target };
                var spot = at is null ? placement.Beside(sheet, anchor, content.NaturalSize, sheet.Objects) : new SlicerSpot(anchor, Twip.Zero);
                var placed = new PlacedObject
                {
                    Id = id,
                    Content = follower.Refreshed(workbook, content, Labels),
                    Anchor = spot.Anchor,
                    OffsetX = spot.OffsetX,
                    Size = content.NaturalSize,
                    ZOrder = sheet.Objects.Count == 0 ? 0 : sheet.Objects.Max(known => known.ZOrder) + 1,
                };
                sheet.Objects.Add(placed);
                inserted.Add(placed);
            }
            return true;
        });
        Context.RequestRefresh();
        Context.SelectObject(inserted[^1]);
        return null;
    }

    private CellAddress AnchorBeside(Workbook workbook, Worksheet sheet, SlicerSource source)
    {
        var output = workbook.Pivots.FirstOrDefault(pivot => source.PivotIds.Contains(pivot.Id) && pivot.DestinationSheet == sheet.Name)?.OutputRange
            ?? workbook.DatabaseRanges.At(Context.SheetIndex, Context.Selection.Start)?.Range
            ?? sheet.AutoFilter.Range;
        return output is { } range ? new CellAddress(range.Start.Row, Math.Min(range.End.Column + 2, CellAddress.MaxColumns - 1)) : Context.Selection.Start;
    }

    private string DefineTable(Workbook workbook, Worksheet sheet)
    {
        var range = sheet.AutoFilter.Range ?? regions.CurrentRegion(sheet, Context.Selection.Start);
        var index = workbook.IndexOf(sheet);
        if (workbook.DatabaseRanges.All.FirstOrDefault(known => known.SheetIndex == index && known.Range == range) is { } present) return present.Name;
        var prefix = texts["slicer.tablePrefix"];
        var number = 1;
        while (workbook.DatabaseRanges.Find(prefix + number) is not null || workbook.FindName(prefix + number) is not null) number++;
        workbook.DatabaseRanges.Define(new DatabaseRange { Name = prefix + number, SheetIndex = index, Range = range });
        return prefix + number;
    }

    private string Unique(string wanted, HashSet<string> names)
    {
        var candidate = wanted;
        for (var number = 1; !names.Add(candidate); number++) candidate = $"{wanted} {number}";
        return candidate;
    }

    public string? Choose(string objectId, IReadOnlyCollection<string>? keys)
    {
        if (Find(objectId) is not var (workbook, sheet, _, content) || content is not SlicerObject slicer) return texts["slicer.gone"];
        if (Refused(workbook, sheet, content) is { } refused) return refused;
        var selected = keys is null || keys.Count == 0 || slicer.Items.All(item => keys.Contains(item.Key)) ? null : keys;
        if (selected is null ? !slicer.IsFiltering : slicer.Items.Where(item => item.Selected).Select(item => item.Key).ToHashSet(StringComparer.Ordinal).SetEquals(selected)) return null;
        var title = texts[selected is null ? "command.ledger.slicer.clear.title" : "history.ledger.slicer.filter"];
        return slicer.Target.TableName is null
            ? Filtered(workbook, filtering.Touched(workbook, content), title, () => filtering.Select(workbook, slicer, selected, Labels))
            : FilteredTable(workbook, slicer, title, () => filtering.Select(workbook, slicer, selected, Labels));
    }

    public string? ChoosePeriod(string objectId, DateOnly? first, DateOnly? last)
    {
        if (Find(objectId) is not var (workbook, sheet, _, content) || content is not TimelineObject timeline) return texts["slicer.gone"];
        if (Refused(workbook, sheet, content) is { } refused) return refused;
        if (timeline.SelectedFirst == first && timeline.SelectedLast == last) return null;
        return Filtered(workbook, filtering.Touched(workbook, content), texts[first is null ? "command.ledger.slicer.clear.title" : "history.ledger.slicer.filter"],
            () => filtering.Select(workbook, timeline, first, last, Labels));
    }

    public string? Connect(string objectId, IReadOnlyList<string> pivotIds)
    {
        ArgumentNullException.ThrowIfNull(pivotIds);
        if (Find(objectId) is not var (workbook, sheet, _, content)) return texts["slicer.gone"];
        if (content.Target.PivotIds.ToHashSet(StringComparer.Ordinal).SetEquals(pivotIds)) return null;
        var changed = workbook.Pivots.Where(pivot => pivotIds.Contains(pivot.Id) != content.Target.PivotIds.Contains(pivot.Id)).ToList();
        if (Refused(workbook, sheet, content) is { } refused) return refused;
        if (changed.Any(pivot => workbook.FindSheet(pivot.DestinationSheet)?.Protection.IsEnabled == true)) return texts["status.protection.locked"];
        return Filtered(workbook, [sheet, .. changed.Select(pivot => workbook.FindSheet(pivot.DestinationSheet)).OfType<Worksheet>()], texts["command.ledger.slicer.connections.title"],
            () => filtering.Connect(workbook, content, pivotIds, Labels));
    }

    public string? Change(string objectId, Func<DataFilterObject, DataFilterObject> change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (Find(objectId) is not var (workbook, sheet, index, content)) return texts["slicer.gone"];
        if (sheet.Protection is { IsEnabled: true, AllowEditObjects: false }) return texts["status.protection.locked"];
        var updated = follower.Refreshed(workbook, change(content), Labels);
        if (updated.Equals(content)) return null;

        var before = sheet.Objects[index];
        var after = before with { Content = updated };
        void Put(PlacedObject placed)
        {
            var at = sheet.Objects.FindIndex(known => known.Id == objectId);
            if (at >= 0) sheet.Objects[at] = placed;
            Context.RequestRefresh();
        }
        Put(after);
        Context.History?.Push(new DelegateAction(texts["history.ledger.slicer.settings"], redo: () => Put(after), undo: () => Put(before)));
        return null;
    }

    public void Scroll(string objectId, Func<DataFilterObject, DataFilterObject> change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (Find(objectId) is not var (_, sheet, index, content)) return;
        var updated = change(content);
        if (updated.Equals(content)) return;
        sheet.Objects[index] = sheet.Objects[index] with { Content = updated };
        Context.RequestRefresh();
    }

    public void Follow(Workbook workbook)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        if (workbook.Sheets.Any(sheet => sheet.Objects.Any(placed => placed.Content is DataFilterObject)) && follower.Follow(workbook, Labels) > 0) Context.RequestRefresh();
    }

    private (Workbook Workbook, Worksheet Sheet, int Index, DataFilterObject Content)? Find(string objectId)
    {
        if (Context.Workbook is not { } workbook) return null;
        foreach (var sheet in workbook.Sheets)
        {
            var index = sheet.Objects.FindIndex(placed => placed.Id == objectId);
            if (index >= 0 && sheet.Objects[index].Content is DataFilterObject content) return (workbook, sheet, index, content);
        }
        return null;
    }

    private string? Refused(Workbook workbook, Worksheet sheet, DataFilterObject content)
    {
        var locked = sheet.Protection is { IsEnabled: true, AllowEditObjects: false }
            || filtering.Touched(workbook, content).Any(touched => touched.Protection.IsEnabled)
            || tables.Find(workbook, content.Target) is { Sheet.Protection: { IsEnabled: true, AllowFilter: false } };
        return locked ? texts["status.protection.locked"] : null;
    }

    private string? Filtered(Workbook workbook, IReadOnlyList<Worksheet> touched, string title, Func<OperationResult<int>> change)
    {
        var captured = touched.Distinct().ToList();
        if (captured.Count == 0) return texts["slicer.unconnected"];
        var result = Scoped(workbook, captured, title, change, outcome => outcome.Succeeded);
        Context.RequestRefresh();
        return result.Succeeded ? null : Describe(result.Diagnostics[0]);
    }

    private string? FilteredTable(Workbook workbook, SlicerObject slicer, string title, Func<OperationResult<int>> change)
    {
        if (tables.Find(workbook, slicer.Target) is not { } table) return texts["slicer.unconnected"];
        var before = (Filter: table.Sheet.AutoFilter.Save(), table.Definition);
        var result = change();
        if (!result.Succeeded) return Describe(result.Diagnostics[0]);
        var after = (Filter: table.Sheet.AutoFilter.Save(), Definition: workbook.DatabaseRanges.Find(table.Definition.Name)!);

        void Restore((AutoFilterMemento Filter, DatabaseRange Definition) state)
        {
            table.Sheet.AutoFilter.Restore(state.Filter);
            workbook.DatabaseRanges.Define(state.Definition);
            follower.Follow(workbook, Labels);
            rangeFilters.Refresh(Context, table.Sheet);
        }
        rangeFilters.Refresh(Context, table.Sheet);
        Context.History?.Push(new DelegateAction(title, redo: () => Restore(after), undo: () => Restore(before)));
        return null;
    }

    private bool Scoped(Workbook workbook, IReadOnlyList<Worksheet> sheets, string title, Func<bool> change) => Scoped(workbook, sheets, title, change, done => done);

    private T Scoped<T>(Workbook workbook, IReadOnlyList<Worksheet> sheets, string title, Func<T> change, Func<T, bool> applied)
    {
        if (Context.Engine is not { } engine || Context.History is not { } history) return change();
        var before = checkpoints.Capture(workbook, sheets);
        var result = change();
        if (!applied(result))
        {
            checkpoints.Restore(engine, workbook, before);
            return result;
        }
        var after = checkpoints.Capture(workbook, sheets);
        history.Push(new DelegateAction(title,
            redo: () => checkpoints.Restore(engine, workbook, after),
            undo: () => checkpoints.Restore(engine, workbook, before)));
        return result;
    }

    private string Describe(Diagnostic diagnostic) => texts.Format($"pivot.diagnostic.{diagnostic.Code}", diagnostic.Location ?? string.Empty);
}
