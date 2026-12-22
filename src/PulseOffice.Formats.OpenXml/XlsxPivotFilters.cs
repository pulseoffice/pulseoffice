using System.Globalization;
using DocumentFormat.OpenXml.Spreadsheet;
using PulseOffice.Sheets.Pivot;
using PivotArea = PulseOffice.Sheets.Pivot.PivotArea;
using PivotField = PulseOffice.Sheets.Pivot.PivotField;

namespace PulseOffice.Formats.OpenXml;

internal sealed class XlsxPivotFilters
{
    public uint? WrittenDataIndex(PivotDefinition pivot, int valueIndex)
    {
        var values = pivot.In(PivotArea.Value).ToList();
        return valueIndex < 0 || valueIndex >= values.Count ? null : (uint)valueIndex;
    }

    public int? ModelValueIndex(List<PivotField> fields, uint dataIndex)
    {
        var values = fields.Where(field => field.Area == PivotArea.Value).OrderBy(field => field.AreaOrder).ToList();
        return dataIndex < values.Count ? (int)dataIndex : null;
    }

    private readonly IReadOnlyDictionary<PivotLabelFilterKind, PivotFilterValues> _labelFilters = new Dictionary<PivotLabelFilterKind, PivotFilterValues>
    {
        [PivotLabelFilterKind.Equal] = PivotFilterValues.CaptionEqual,
        [PivotLabelFilterKind.NotEqual] = PivotFilterValues.CaptionNotEqual,
        [PivotLabelFilterKind.BeginsWith] = PivotFilterValues.CaptionBeginsWith,
        [PivotLabelFilterKind.NotBeginsWith] = PivotFilterValues.CaptionNotBeginsWith,
        [PivotLabelFilterKind.EndsWith] = PivotFilterValues.CaptionEndsWith,
        [PivotLabelFilterKind.NotEndsWith] = PivotFilterValues.CaptionNotEndsWith,
        [PivotLabelFilterKind.Contains] = PivotFilterValues.CaptionContains,
        [PivotLabelFilterKind.NotContains] = PivotFilterValues.CaptionNotContains,
        [PivotLabelFilterKind.GreaterThan] = PivotFilterValues.CaptionGreaterThan,
        [PivotLabelFilterKind.GreaterThanOrEqual] = PivotFilterValues.CaptionGreaterThanOrEqual,
        [PivotLabelFilterKind.LessThan] = PivotFilterValues.CaptionLessThan,
        [PivotLabelFilterKind.LessThanOrEqual] = PivotFilterValues.CaptionLessThanOrEqual,
        [PivotLabelFilterKind.Between] = PivotFilterValues.CaptionBetween,
        [PivotLabelFilterKind.NotBetween] = PivotFilterValues.CaptionNotBetween,
    };

    private readonly IReadOnlyDictionary<PivotValueFilterKind, PivotFilterValues> _valueFilters = new Dictionary<PivotValueFilterKind, PivotFilterValues>
    {
        [PivotValueFilterKind.Equal] = PivotFilterValues.ValueEqual,
        [PivotValueFilterKind.NotEqual] = PivotFilterValues.ValueNotEqual,
        [PivotValueFilterKind.GreaterThan] = PivotFilterValues.ValueGreaterThan,
        [PivotValueFilterKind.GreaterThanOrEqual] = PivotFilterValues.ValueGreaterThanOrEqual,
        [PivotValueFilterKind.LessThan] = PivotFilterValues.ValueLessThan,
        [PivotValueFilterKind.LessThanOrEqual] = PivotFilterValues.ValueLessThanOrEqual,
        [PivotValueFilterKind.Between] = PivotFilterValues.ValueBetween,
        [PivotValueFilterKind.NotBetween] = PivotFilterValues.ValueNotBetween,
    };

    public PivotFilters? Write(PivotDefinition pivot, Func<PivotField, int> indexOf, XlsxPivotGroups groups, Func<string, int> columnOf, PulseOffice.Sheets.CalculationSettings calendar)
    {
        var filters = new PivotFilters();
        var id = 1u;
        foreach (var field in pivot.Fields.Where(candidate => !candidate.IsCalculated && candidate.Area is PivotArea.Row or PivotArea.Column))
        {
            if (indexOf(field) < 0) continue;
            var target = (uint)groups.Expand(field)[^1];
            if (field.LabelFilter is { } label)
                filters.AppendChild(new PivotFilter(Criteria(new CustomFilter { Val = label.Value }))
                {
                    Field = target, Type = _labelFilters[label.Kind], EvaluationOrder = -1, Id = id++,
                    StringValue1 = label.Value, StringValue2 = label.Second,
                });
            if (field.ValueFilter is { } value && WrittenDataIndex(pivot, value.ValueField) is { } valueMeasure)
                filters.AppendChild(new PivotFilter(Criteria(new CustomFilter { Val = value.Value.ToString("R", CultureInfo.InvariantCulture) }))
                {
                    Field = target, Type = _valueFilters[value.Kind], EvaluationOrder = -1, Id = id++, MeasureField = valueMeasure,
                    StringValue1 = value.Value.ToString("R", CultureInfo.InvariantCulture),
                    StringValue2 = value.Second?.ToString("R", CultureInfo.InvariantCulture),
                });
            if (field.TopFilter is not { Count: > 0 } top || WrittenDataIndex(pivot, top.ValueField) is not { } measure) continue;
            filters.AppendChild(new PivotFilter(new AutoFilter(new FilterColumn(new Top10
            {
                Val = top.Count,
                FilterValue = top.Count,
                Top = top.FromBottom ? false : null,
            }) { ColumnId = 0u }) { Reference = "A1" })
            {
                Field = target,
                Type = PivotFilterValues.Count,
                EvaluationOrder = -1,
                Id = id++,
                MeasureField = measure,
            });
        }
        foreach (var range in pivot.DateRanges)
        {
            if (columnOf(range.SourceName) is not (var column and >= 0)) continue;
            var first = SerialText(range.First, calendar);
            var last = SerialText(range.Last, calendar);
            filters.AppendChild(new PivotFilter(new AutoFilter(new FilterColumn(new CustomFilters(
                new CustomFilter { Operator = FilterOperatorValues.GreaterThanOrEqual, Val = first },
                new CustomFilter { Operator = FilterOperatorValues.LessThanOrEqual, Val = last }) { And = true }) { ColumnId = 0u }) { Reference = "A1" })
            {
                Field = (uint)column, Type = PivotFilterValues.DateBetween, EvaluationOrder = -1, Id = id++, Name = range.SourceName,
                StringValue1 = IsoText(range.First), StringValue2 = IsoText(range.Last),
            });
        }
        if (!filters.HasChildren) return null;
        filters.Count = (uint)filters.ChildElements.Count;
        return filters;
    }

    private AutoFilter Criteria(CustomFilter filter) =>
        new(new FilterColumn(new CustomFilters(filter)) { ColumnId = 0u }) { Reference = "A1" };

    private string IsoText(DateOnly date) => date.ToDateTime(TimeOnly.MinValue).ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture);

    private string SerialText(DateOnly date, PulseOffice.Sheets.CalculationSettings calendar) =>
        (date.DayNumber - calendar.DateEpoch.DayNumber).ToString(CultureInfo.InvariantCulture);

    public IReadOnlyList<PivotDateRange> DateRanges(PivotTableDefinition definition, IReadOnlyList<string> names, PulseOffice.Sheets.CalculationSettings calendar)
    {
        var ranges = new List<PivotDateRange>();
        foreach (var filter in definition.GetFirstChild<PivotFilters>()?.Elements<PivotFilter>() ?? [])
        {
            if (filter.Type?.Value != PivotFilterValues.DateBetween || filter.Field?.Value is not { } field || field >= names.Count) continue;
            var bounds = filter.Descendants<CustomFilter>().Select(custom => custom.Val?.Value).ToList();
            var first = DateOf(bounds.ElementAtOrDefault(0) ?? filter.StringValue1?.Value, calendar);
            var last = DateOf(bounds.ElementAtOrDefault(1) ?? filter.StringValue2?.Value, calendar);
            if (first is { } from && last is { } to) ranges.Add(new PivotDateRange(names[(int)field], from, to));
        }
        return ranges;
    }

    private DateOnly? DateOf(string? text, PulseOffice.Sheets.CalculationSettings calendar) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var serial) && calendar.TryDateOf(serial, out var date) ? DateOnly.FromDateTime(date)
        : DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out var moment) ? DateOnly.FromDateTime(moment)
        : null;

    public void Read(PivotTableDefinition definition, List<PivotField> fields, IReadOnlyDictionary<int, int> positions)
    {
        foreach (var filter in definition.GetFirstChild<PivotFilters>()?.Elements<PivotFilter>() ?? [])
        {
            if (filter.Type?.Value is not { } type || filter.Field?.Value is not { } filtered
                || !positions.TryGetValue((int)filtered, out var target) || fields[target].Area is not (PivotArea.Row or PivotArea.Column)) continue;
            var first = filter.StringValue1?.Value ?? string.Empty;
            var second = filter.StringValue2?.Value is { Length: > 0 } upperText ? upperText : null;
            var labelKind = _labelFilters.Where(pair => pair.Value == type).Select(pair => (PivotLabelFilterKind?)pair.Key).FirstOrDefault();
            var valueKind = _valueFilters.Where(pair => pair.Value == type).Select(pair => (PivotValueFilterKind?)pair.Key).FirstOrDefault();
            if (labelKind is { } byLabel)
                fields[target] = fields[target] with { LabelFilter = new PivotLabelFilter(byLabel, first, second) };
            else if (valueKind is { } byValue
                && ModelValueIndex(fields, filter.MeasureField?.Value ?? 0u) is { } measure
                && double.TryParse(first, NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
                fields[target] = fields[target] with
                {
                    ValueFilter = new PivotValueFilter(byValue, measure, number,
                        double.TryParse(second, NumberStyles.Float, CultureInfo.InvariantCulture, out var upper) ? upper : null),
                };
        }
    }
}
