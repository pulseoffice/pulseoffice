namespace PulseOffice.Sheets.Pivot;

public sealed class PivotRowFilter
{
    private readonly List<(IReadOnlyList<string> Keys, HashSet<string> Excluded)> _exclusions = [];
    private readonly List<(int Column, double First, double After)> _ranges = [];
    private readonly IPivotSource _source;

    public PivotRowFilter(PivotDefinition definition, IPivotSource source, IPivotKeyColumns keys, Func<PivotField, bool>? without = null, bool ignoreDates = false)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(keys);
        _source = source;

        foreach (var field in definition.Fields)
        {
            if (field.Area == PivotArea.Value || field.IsCalculated || field.ExcludedValues.Count == 0 || without?.Invoke(field) == true) continue;
            _exclusions.Add((keys.Of(source, field), field.ExcludedValues.ToHashSet(StringComparer.Ordinal)));
        }

        if (ignoreDates) return;
        var epoch = source.DateEpoch ?? new DateOnly(1899, 12, 30);
        foreach (var range in definition.DateRanges)
        {
            var column = ColumnOf(source, range.SourceName);
            if (column >= 0) _ranges.Add((column, range.First.DayNumber - epoch.DayNumber, range.Last.DayNumber - epoch.DayNumber + 1.0));
        }
    }

    public bool Keeps(int row)
    {
        foreach (var (keys, excluded) in _exclusions)
            if (excluded.Contains(keys[row])) return false;
        foreach (var (column, first, after) in _ranges)
            if (!_source.ValueAt(row, column).TryCoerceToNumber(out var serial) || serial < first || serial >= after) return false;
        return true;
    }

    private static int ColumnOf(IPivotSource source, string name)
    {
        for (var column = 0; column < source.Headers.Count; column++)
            if (string.Equals(source.Headers[column], name, StringComparison.Ordinal)) return column;
        return -1;
    }
}
