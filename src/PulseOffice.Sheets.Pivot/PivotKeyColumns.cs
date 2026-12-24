using System.Runtime.CompilerServices;

namespace PulseOffice.Sheets.Pivot;

public interface IPivotKeyColumns
{
    IReadOnlyList<string> Of(IPivotSource source, PivotField field);
}

public sealed class PivotKeyColumns(IPivotGrouping grouping) : IPivotKeyColumns
{
    private sealed record ColumnKey(int Column, DateGrouping Dates, bool PartOnly, double? Interval, IReadOnlyList<PivotItemGroup> Groups, PivotGroupBounds? Bounds)
    {
        public bool Equals(ColumnKey? other) =>
            other is not null && Column == other.Column && Dates == other.Dates && PartOnly == other.PartOnly
            && Interval == other.Interval && Bounds == other.Bounds && Groups.SequenceEqual(other.Groups);

        public override int GetHashCode() => HashCode.Combine(Column, Dates, PartOnly, Interval, Groups.Count);
    }

    private readonly ConditionalWeakTable<IPivotSource, Dictionary<ColumnKey, string[]>> _columns = [];

    public IReadOnlyList<string> Of(IPivotSource source, PivotField field)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(field);
        if (source is not SnapshotPivotSource) return Keys(source, field);

        var known = _columns.GetOrCreateValue(source);
        var key = new ColumnKey(field.SourceColumnIndex, field.DateGrouping, field.DatePartOnly, field.NumericGroupInterval, field.ManualGroups, field.GroupBounds);
        lock (known)
        {
            if (!known.TryGetValue(key, out var keys)) known[key] = keys = Keys(source, field);
            return keys;
        }
    }

    private string[] Keys(IPivotSource source, PivotField field)
    {
        var keys = new string[source.RowCount];
        var interned = new Dictionary<Values.CellValue, string>();
        for (var row = 0; row < keys.Length; row++)
        {
            var value = source.ValueAt(row, field.SourceColumnIndex);
            if (!interned.TryGetValue(value, out var key)) interned[value] = key = grouping.KeyOf(value, field);
            keys[row] = key;
        }
        return keys;
    }
}
