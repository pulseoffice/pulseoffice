using System.Globalization;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Spreadsheet;
using PulseOffice.Sheets.Pivot;
using PivotField = PulseOffice.Sheets.Pivot.PivotField;

namespace PulseOffice.Formats.OpenXml;

public sealed class XlsxPivotGroupReader
{
    private readonly IReadOnlyList<(GroupByValues By, DateGrouping Grouping)> _dateParts =
    [
        (GroupByValues.Seconds, DateGrouping.Seconds), (GroupByValues.Minutes, DateGrouping.Minutes),
        (GroupByValues.Hours, DateGrouping.Hours), (GroupByValues.Days, DateGrouping.Days),
        (GroupByValues.Months, DateGrouping.Months), (GroupByValues.Quarters, DateGrouping.Quarters),
        (GroupByValues.Years, DateGrouping.Years),
    ];

    private readonly XlsxPivotGroupWriter _writer = new();

    public bool IsGrouped(CacheField cacheField) => RangeOf(cacheField) is not null || DiscreteOf(cacheField) is not null;

    public int SourceIndexOf(IReadOnlyList<CacheField> cacheFields, int index)
    {
        ArgumentNullException.ThrowIfNull(cacheFields);
        for (var steps = 0; steps < cacheFields.Count; steps++)
        {
            if (cacheFields[index].DatabaseField?.Value != false || cacheFields[index].FieldGroup?.Base?.Value is not { } below
                || below >= cacheFields.Count || below == index) return index;
            index = (int)below;
        }
        return index;
    }

    public PivotField Grouped(PivotField field, IReadOnlyList<CacheField> cacheFields, int index, Func<OpenXmlElement, string> keyOf, PulseOffice.Sheets.CalculationSettings calendar)
    {
        ArgumentNullException.ThrowIfNull(calendar);
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(cacheFields);
        ArgumentNullException.ThrowIfNull(keyOf);
        if (DiscreteOf(cacheFields[index]) is not null) return field with { ManualGroups = ManualGroups(cacheFields, index, keyOf) };
        if (RangeOf(cacheFields[index]) is not { } range) return field;
        var by = range.GroupBy?.Value ?? GroupByValues.Range;
        if (by == GroupByValues.Range)
            return range.GroupInterval?.Value is { } interval and > 0
                ? field with { NumericGroupInterval = interval, GroupBounds = Bounds(range.AutoStart?.Value == false ? range.StartNumber?.Value : null, range.AutoEnd?.Value == false ? range.EndNum?.Value : null) }
                : field;
        foreach (var (value, grouping) in _dateParts)
            if (value == by)
                return field with
                {
                    DateGrouping = grouping,
                    DatePartOnly = true,
                    GroupBounds = Bounds(
                        range.AutoStart?.Value == false && range.StartDate?.Value is { } first ? calendar.SerialOf(first) : null,
                        range.AutoEnd?.Value == false && range.EndDate?.Value is { } last ? calendar.SerialOf(last) : null),
                };
        return field;
    }

    private PivotGroupBounds? Bounds(double? start, double? end) => start is null && end is null ? null : new PivotGroupBounds(start, end);

    public IReadOnlyList<string?> KeysOf(IReadOnlyList<CacheField> cacheFields, int index, Func<OpenXmlElement, string> keyOf)
    {
        ArgumentNullException.ThrowIfNull(cacheFields);
        ArgumentNullException.ThrowIfNull(keyOf);
        var cacheField = cacheFields[index];
        if (RangeOf(cacheField) is not { } range)
            return [.. (IsGrouped(cacheField) ? cacheField.FieldGroup!.GetFirstChild<GroupItems>()?.ChildElements : cacheField.SharedItems?.ChildElements)?.Select(keyOf) ?? []];

        var by = range.GroupBy?.Value ?? GroupByValues.Range;
        if (by == GroupByValues.Range)
        {
            var count = cacheField.FieldGroup!.GetFirstChild<GroupItems>()?.ChildElements.Count ?? 0;
            var start = range.StartNumber?.Value ?? 0;
            var interval = range.GroupInterval?.Value ?? 1;
            string? below = range.AutoStart?.Value == false ? PivotGrouping.Below + Format(start) : null;
            string? above = range.AutoEnd?.Value == false && range.EndNum?.Value is { } end ? PivotGrouping.Above + Format(end) : null;
            return [.. Enumerable.Range(0, count).Select(at => at == 0 ? below : at == count - 1 ? above : Format(start + (at - 1) * interval) + "-" + Format(start + at * interval))];
        }

        var part = _dateParts.First(entry => entry.By == by).Grouping;
        var first = range.StartDate?.Value ?? new DateTime(1900, 1, 1);
        var last = range.EndDate?.Value ?? first.AddDays(1);
        string? before = range.AutoStart?.Value == false ? PivotGrouping.Below + first.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : null;
        string? after = range.AutoEnd?.Value == false ? PivotGrouping.Above + last.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : null;
        return [before, .. _writer.ItemsOf(part, first, last).Select(item => (string?)item.Key), after];
    }

    private RangeProperties? RangeOf(CacheField cacheField) => cacheField.FieldGroup?.GetFirstChild<RangeProperties>();

    private DiscreteProperties? DiscreteOf(CacheField cacheField) => cacheField.FieldGroup?.GetFirstChild<DiscreteProperties>();

    private string Format(double value) => Math.Round(value, 12).ToString("0.############", CultureInfo.InvariantCulture);

    private List<PivotItemGroup> ManualGroups(IReadOnlyList<CacheField> cacheFields, int index, Func<OpenXmlElement, string> keyOf)
    {
        var source = SourceIndexOf(cacheFields, index);
        var baseKeys = cacheFields[source].SharedItems?.ChildElements.Select(keyOf).ToList() ?? [];
        var groupKeys = cacheFields[index].FieldGroup!.GetFirstChild<GroupItems>()?.ChildElements.Select(keyOf).ToList() ?? [];
        var members = new Dictionary<int, List<string>>();
        for (var at = 0; at < baseKeys.Count; at++)
        {
            if (PositionIn(cacheFields, index, at, cacheFields.Count) is not (var position and >= 0) || position >= groupKeys.Count) continue;
            if (!members.TryGetValue(position, out var list)) members[position] = list = [];
            list.Add(baseKeys[at]);
        }

        return [.. members.OrderBy(pair => pair.Key)
            .Where(pair => pair.Value.Count > 1 || PivotValues.NameOf(pair.Value[0]) != PivotValues.NameOf(groupKeys[pair.Key]))
            .Select(pair => new PivotItemGroup(PivotValues.NameOf(groupKeys[pair.Key]), pair.Value))];
    }

    private int PositionIn(IReadOnlyList<CacheField> cacheFields, int index, int item, int depth)
    {
        if (depth == 0 || DiscreteOf(cacheFields[index]) is not { } discrete) return item;
        var below = cacheFields[index].FieldGroup!.Base?.Value is { } known && known < cacheFields.Count && known != index
            ? PositionIn(cacheFields, (int)known, item, depth - 1)
            : item;
        return below >= 0 && below < discrete.ChildElements.Count && discrete.ChildElements[below] is FieldItem { Val.Value: var position } ? (int)position : -1;
    }
}
