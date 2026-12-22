using PulseOffice.Sheets.Pivot;
using PulseOffice.Sheets.Values;

namespace PulseOffice.Formats.OpenXml;

internal sealed class XlsxPivotCacheColumn(string name, List<CellValue> values)
{
    public string? DateFormat { get; init; }

    public bool HoldsDates => DateFormat is not null && values.Any(value => value.Kind == ValueKind.Number) && values.All(value => value.Kind is ValueKind.Number or ValueKind.Empty);

    public string Name => name;

    public List<CellValue> Values => values;

    public bool IsAxis { get; set; }

    public List<CellValue> Items { get; } = values.Distinct().ToList();

    private Dictionary<CellValue, int>? _positions;

    public int IndexOf(CellValue value)
    {
        _positions ??= Items.Select((item, position) => (item, position)).ToDictionary(pair => pair.item, pair => pair.position);
        return _positions.TryGetValue(value, out var position) ? position : -1;
    }

    private Dictionary<string, int>? _keyPositions;

    public int IndexOfKey(string key)
    {
        if (_keyPositions is null)
        {
            _keyPositions = new Dictionary<string, int>(StringComparer.Ordinal);
            for (var position = 0; position < Items.Count; position++)
                _keyPositions.TryAdd(PivotValues.KeyOf(Items[position]), position);
        }
        return _keyPositions.TryGetValue(key, out var found) ? found : -1;
    }
}
