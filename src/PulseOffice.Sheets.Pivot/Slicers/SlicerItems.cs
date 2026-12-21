using PulseOffice.Document.Slicers;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Formatting;
using PulseOffice.Sheets.Values;

namespace PulseOffice.Sheets.Pivot.Slicers;

public interface ISlicerItems
{
    IReadOnlyList<SlicerItem>? Of(Workbook workbook, SlicerObject slicer, PivotLabels labels);

    (DateOnly First, DateOnly Last)? DatesOf(Workbook workbook, SlicerTarget target);
}

public sealed class SlicerItems(IPivotSources sources, IPivotKeyColumns keys, IPivotGrouping grouping, ISlicerFields fields, ISlicerTables tables, ISheetFilter filters, INumberFormatter formatter) : ISlicerItems
{
    private readonly PivotItemOrder _order = new(grouping);
    private readonly PivotItemCells _cells = new();

    public IReadOnlyList<SlicerItem>? Of(Workbook workbook, SlicerObject slicer, PivotLabels labels)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        ArgumentNullException.ThrowIfNull(slicer);
        ArgumentNullException.ThrowIfNull(labels);
        return slicer.Target.TableName is null ? OfPivots(workbook, slicer, labels) : OfTable(workbook, slicer, labels);
    }

    private IReadOnlyList<SlicerItem>? OfPivots(Workbook workbook, SlicerObject slicer, PivotLabels labels)
    {
        PivotField? shown = null;
        IPivotSource? shownSource = null;
        var order = new HashSet<string>(StringComparer.Ordinal);
        var present = new HashSet<string>(StringComparer.Ordinal);
        foreach (var pivot in workbook.Pivots.Where(pivot => slicer.Target.PivotIds.Contains(pivot.Id)))
        {
            if (sources.Open(workbook, pivot) is not { } source || fields.Resolve(pivot, source, slicer.Target) is not { } field) continue;
            shown ??= field;
            shownSource ??= source;
            var column = keys.Of(source, field);
            var filter = new PivotRowFilter(pivot, source, keys, other => ReferenceEquals(other, field));
            order.UnionWith(column);
            for (var row = 0; row < source.RowCount; row++)
                if (!present.Contains(column[row]) && filter.Keeps(row)) present.Add(column[row]);
        }

        if (shown is null || shownSource is null) return null;
        var excluded = shown.ExcludedValues.ToHashSet(StringComparer.Ordinal);
        var format = shown.IsGrouped ? null : FormatOf(workbook, slicer.Target);
        return Ordered(slicer, order, shown, labels, format, key => !excluded.Contains(key), present.Contains);
    }

    private IReadOnlyList<SlicerItem>? OfTable(Workbook workbook, SlicerObject slicer, PivotLabels labels)
    {
        if (tables.Find(workbook, slicer.Target) is not { } table) return null;
        var field = new PivotField { SourceName = slicer.Target.FieldName, SourceColumnIndex = table.Column };
        if (sources.Open(workbook, table.AsSource()) is not { } source) return null;

        var column = keys.Of(source, field);
        var others = table.Filters.Where(filter => filter.ColumnOffset != table.Column).ToList();
        var hidden = others.Count == 0 ? null : filters.RowsToHide(table.Sheet, table.Range, others, true, workbook.Styles);
        var present = new HashSet<string>(StringComparer.Ordinal);
        for (var row = 0; row < source.RowCount; row++)
            if (hidden is null || !hidden.Contains(table.Range.Start.Row + 1 + row)) present.Add(column[row]);

        var own = table.Filters.FirstOrDefault(filter => filter.ColumnOffset == table.Column);
        bool Selected(string key) => own is null || (key.Length == 0 ? own.IncludeBlanks : own.AllowedValues?.Contains(PivotValues.NameOf(key)) ?? true);
        return Ordered(slicer, column.ToHashSet(StringComparer.Ordinal), field, labels, FormatOf(workbook, slicer.Target), Selected, present.Contains);
    }

    private List<SlicerItem> Ordered(SlicerObject slicer, HashSet<string> all, PivotField field, PivotLabels labels, NumberFormat? format, Func<string, bool> selected, Func<string, bool> present)
    {
        var sorted = all.ToList();
        var ordering = field with { SortDescending = slicer.SortDescending };
        sorted.Sort((left, right) => _order.Compare(left, right, ordering));
        var items = sorted.Select(key => new SlicerItem(key, LabelOf(key, field, labels, format), selected(key), present(key)));
        return slicer.ItemsWithoutDataLast ? [.. items.OrderBy(item => !item.HasData)] : [.. items];
    }

    private string LabelOf(string key, PivotField field, PivotLabels labels, NumberFormat? format) =>
        format is not null && _cells.Value(key, field, labels) is { Kind: ValueKind.Number } number
            ? formatter.Format(number, format).Text
            : _cells.Display(key, field, labels);

    private NumberFormat? FormatOf(Workbook workbook, SlicerTarget target)
    {
        if (Located(workbook, target) is not var (sheet, range, column)) return null;
        for (var row = range.Start.Row + 1; row <= Math.Min(range.End.Row, sheet.LastUsedRow); row++)
        {
            var address = new CellAddress(row, range.Start.Column + column);
            if (sheet.GetValue(address).Kind != ValueKind.Number) continue;
            var id = workbook.Styles.Get(sheet.StyleIdAt(address)).NumberFormatId;
            return id == 0 ? null : workbook.NumberFormats.Get(id);
        }
        return null;
    }

    private (Worksheet Sheet, CellRange Range, int Column)? Located(Workbook workbook, SlicerTarget target)
    {
        if (target.TableName is not null) return tables.Find(workbook, target) is { } table ? (table.Sheet, table.Range, table.Column) : null;
        if (workbook.Pivots.FirstOrDefault(pivot => target.PivotIds.Contains(pivot.Id)) is not { IsExternal: false } definition
            || workbook.FindSheet(definition.SourceSheet) is not { } sheet || sources.Open(workbook, definition) is not { } source) return null;
        var column = source.Headers.ToList().IndexOf(target.FieldName);
        return column < 0 ? null : (sheet, definition.SourceRange, column);
    }

    public (DateOnly First, DateOnly Last)? DatesOf(Workbook workbook, SlicerTarget target)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        ArgumentNullException.ThrowIfNull(target);
        double? low = null, high = null;
        var calendar = workbook.Calculation;
        foreach (var pivot in workbook.Pivots.Where(pivot => target.PivotIds.Contains(pivot.Id)))
        {
            if (sources.Open(workbook, pivot) is not { } source || source.Headers.ToList().IndexOf(target.FieldName) is not (var column and >= 0)) continue;
            for (var row = 0; row < source.RowCount; row++)
            {
                var value = source.ValueAt(row, column);
                if (value.IsEmpty) continue;
                if (value.Kind != ValueKind.Number || !calendar.TryDateOf(value.AsNumber(), out _)) return null;
                low = Math.Min(low ?? value.AsNumber(), value.AsNumber());
                high = Math.Max(high ?? value.AsNumber(), value.AsNumber());
            }
        }

        return low is { } first && high is { } last && calendar.TryDateOf(first, out var from) && calendar.TryDateOf(last, out var to)
            ? (DateOnly.FromDateTime(from), DateOnly.FromDateTime(to))
            : null;
    }
}
