using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Spreadsheet;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Pivot;
using CellValue = PulseOffice.Sheets.Values.CellValue;
using FilePivotField = DocumentFormat.OpenXml.Spreadsheet.PivotField;
using PivotArea = PulseOffice.Sheets.Pivot.PivotArea;
using PivotField = PulseOffice.Sheets.Pivot.PivotField;

namespace PulseOffice.Formats.OpenXml;

internal sealed record XlsxPivotAxes(List<PivotField> Fields, IReadOnlyDictionary<int, int> Positions);

internal sealed class XlsxPivotAxisReader
{
    private readonly OoxmlTextEscape _escape = new();
    private readonly XlsxPivotGroupReader _groups = new();
    private readonly XlsxPivotLevelNotes _notes = new();
    private CalculationSettings _calendar = CalculationSettings.Default;

    public XlsxPivotAxes Read(PivotTableDefinition definition, List<CacheField> cacheFields, List<FilePivotField> pivotFields, CalculationSettings calendar)
    {
        _calendar = calendar;
        var fields = new List<PivotField>();
        var positions = new Dictionary<int, int>();
        var notes = _notes.Read(definition);

        Add(definition.RowFields?.Elements<Field>().Select(field => field.Index?.Value ?? -1), PivotArea.Row);
        Add(definition.ColumnFields?.Elements<Field>().Select(field => field.Index?.Value ?? -1), PivotArea.Column);
        Add(definition.PageFields?.Elements<PageField>().Select(field => field.Field?.Value ?? -1), PivotArea.Filter);
        foreach (var page in definition.PageFields?.Elements<PageField>() ?? [])
            if (page.Item?.Value is { } item && page.Field?.Value is { } index && positions.TryGetValue(index, out var at)
                && KeyAt(cacheFields, pivotFields, index, item) is { } kept)
                fields[at] = fields[at] with { ExcludedValues = KeysOf(cacheFields, index).OfType<string>().Where(key => !string.Equals(key, kept, StringComparison.Ordinal)).ToHashSet(StringComparer.Ordinal) };

        for (var index = 0; index < Math.Min(cacheFields.Count, pivotFields.Count); index++)
        {
            if (positions.ContainsKey(index) || pivotFields[index].Axis is not null || Marked(cacheFields, pivotFields[index], index, item => item.Hidden?.Value == true) is not { Count: > 0 } hidden) continue;
            positions[index] = fields.Count;
            fields.Add(FieldAt(cacheFields, pivotFields, index, PivotArea.Unused, 0) with { ExcludedValues = hidden });
        }
        return new XlsxPivotAxes(fields, positions);

        void Add(IEnumerable<int>? indices, PivotArea area)
        {
            var axis = indices?.Where(index => index >= 0 && index < cacheFields.Count).ToList() ?? [];
            var merged = notes.Where(note => axis.Contains(note.Field) && note.Outer.All(axis.Contains)).ToDictionary(note => note.Field);
            var skipped = merged.Values.SelectMany(note => note.Outer).ToHashSet();
            var order = 0;
            foreach (var index in axis.Where(index => !skipped.Contains(index)))
            {
                var field = FieldAt(cacheFields, pivotFields, index, area, order++);
                if (merged.TryGetValue(index, out var note))
                    field = field with { DatePartOnly = false, ExcludedValues = note.Hidden, CollapsedItems = note.Collapsed };
                positions[index] = fields.Count;
                fields.Add(field);
            }
        }
    }

    public string? KeyAt(List<CacheField> cacheFields, List<FilePivotField> pivotFields, int index, uint item)
    {
        var keys = KeysOf(cacheFields, index);
        var positions = index < pivotFields.Count
            ? pivotFields[index].Items?.Elements<Item>().Where(entry => entry.ItemType is null).Select(entry => entry.Index?.Value).ToList()
            : null;
        uint? shared = positions is { Count: > 0 } ? (item < positions.Count ? positions[(int)item] : null) : item;
        return shared is { } chosen && chosen < keys.Count ? keys[(int)chosen] : null;
    }

    private PivotField FieldAt(List<CacheField> cacheFields, List<FilePivotField> pivotFields, int index, PivotArea area, int order)
    {
        var source = _groups.SourceIndexOf(cacheFields, index);
        var pivotField = index < pivotFields.Count ? pivotFields[index] : null;
        return _groups.Grouped(new PivotField
        {
            SourceName = _escape.Decode(cacheFields[source].Name?.Value ?? string.Empty),
            SourceColumnIndex = source,
            Area = area,
            AreaOrder = order,
            DisplayName = pivotField?.Name?.Value ?? (source == index ? null : cacheFields[index].Name?.Value),
            ShowSubtotals = pivotField?.DefaultSubtotal?.Value != false,
            ShowItemsWithNoData = pivotField?.ShowAll?.Value != false,
            SortDescending = pivotField?.SortType?.Value == FieldSortValues.Descending,
            ExcludedValues = Marked(cacheFields, pivotField, index, item => item.Hidden?.Value == true),
            CollapsedItems = Marked(cacheFields, pivotField, index, item => item.HideDetails?.Value == false),
        }, cacheFields, index, SharedKey, _calendar);
    }

    private HashSet<string> Marked(List<CacheField> cacheFields, FilePivotField? pivotField, int index, Func<Item, bool> mark)
    {
        var marked = pivotField?.Items?.Elements<Item>().Where(item => item.Index is not null && mark(item)).ToList() ?? [];
        if (marked.Count == 0) return [];
        var keys = KeysOf(cacheFields, index);
        return [.. marked.Where(item => item.Index!.Value < keys.Count).Select(item => keys[(int)item.Index!.Value]).OfType<string>()];
    }

    public IReadOnlyList<string?> KeysOf(List<CacheField> cacheFields, int index) => _groups.KeysOf(cacheFields, index, SharedKey);

    private string SharedKey(OpenXmlElement item) => item switch
    {
        NumberItem number => PivotValues.KeyOf(CellValue.Number(number.Val?.Value ?? 0)),
        BooleanItem boolean => PivotValues.KeyOf(CellValue.Boolean(boolean.Val?.Value == true)),
        StringItem text => PivotValues.TextKeyOf(_escape.Decode(text.Val?.Value ?? string.Empty)),
        DateTimeItem date => PivotValues.KeyOf(CellValue.Number(date.Val?.Value is { } moment ? _calendar.SerialOf(moment) : 0)),
        ErrorItem error => error.Val?.Value ?? string.Empty,
        _ => string.Empty,
    };
}
