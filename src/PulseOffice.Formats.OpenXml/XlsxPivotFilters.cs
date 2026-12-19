using System.Globalization;
using DocumentFormat.OpenXml.Spreadsheet;
using PulseOffice.Sheets.Pivot;
using PivotArea = PulseOffice.Sheets.Pivot.PivotArea;
using PivotField = PulseOffice.Sheets.Pivot.PivotField;

namespace PulseOffice.Formats.OpenXml;

internal sealed class XlsxPivotFilters
{
    private readonly XlsxPivotGroupReader _groups = new();

    public uint? WrittenDataIndex(PivotDefinition pivot, int valueIndex)
    {
        var values = pivot.In(PivotArea.Value).ToList();
        if (valueIndex < 0 || valueIndex >= values.Count || values[valueIndex].IsCalculated) return null;
        return (uint)values.Take(valueIndex).Count(field => !field.IsCalculated);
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

    public PivotFilters? Write(PivotDefinition pivot, Func<PivotField, int> indexOf, XlsxPivotGroups groups)
    {
        var filters = new PivotFilters();
        var id = 1u;
        foreach (var field in pivot.Fields.Where(candidate => !candidate.IsCalculated && candidate.Area is PivotArea.Row or PivotArea.Column))
        {
            if (indexOf(field) is not (var at and >= 0)) continue;
            var target = (uint)groups.Expand(at)[^1];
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
        if (!filters.HasChildren) return null;
        filters.Count = (uint)filters.ChildElements.Count;
        return filters;
    }

    private AutoFilter Criteria(CustomFilter filter) =>
        new(new FilterColumn(new CustomFilters(filter)) { ColumnId = 0u }) { Reference = "A1" };

    public void Read(PivotTableDefinition definition, List<PivotField> fields, int cacheFieldCount, List<CacheField> cacheFields)
    {
        foreach (var filter in definition.GetFirstChild<PivotFilters>()?.Elements<PivotFilter>() ?? [])
        {
            if (filter.Type?.Value is not { } type || filter.Field?.Value is not { } filtered || filtered >= cacheFields.Count) continue;
            var source = _groups.SourceIndexOf(cacheFields[(int)filtered], (int)filtered, cacheFieldCount);
            var target = fields.FindIndex(field => field.Area is PivotArea.Row or PivotArea.Column && field.SourceColumnIndex == source);
            if (target < 0) continue;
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
