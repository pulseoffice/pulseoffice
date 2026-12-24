using PulseOffice.Formats;
using System.Globalization;
using System.Xml.Linq;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Pivot;
using static PulseOffice.Formats.Packaging.OdfPackage;

namespace PulseOffice.Formats.Odf;

public sealed class OdfPivotMapper
{
    private readonly XNamespace TableOoo = OdfTableStyleMapper.TableOoo;

    private readonly OdfQualifiedRanges _ranges = new();
    private readonly OdfPivotSourceCodec _external = new();
    private readonly OdfPivotItemNames _items = new();
    private readonly TokenMap<PivotArea> _areas = new(PivotArea.Unused, "hidden",
        (PivotArea.Row, "row"), (PivotArea.Column, "column"), (PivotArea.Value, "data"), (PivotArea.Filter, "page"));
    private readonly TokenMap<PivotAggregation> _aggregations = new(PivotAggregation.Sum, "sum",
        (PivotAggregation.Count, "count"), (PivotAggregation.CountNumbers, "countnums"), (PivotAggregation.Average, "average"),
        (PivotAggregation.Max, "max"), (PivotAggregation.Min, "min"), (PivotAggregation.Product, "product"),
        (PivotAggregation.StandardDeviation, "stdev"), (PivotAggregation.StandardDeviationPopulation, "stdevp"),
        (PivotAggregation.Variance, "var"), (PivotAggregation.VariancePopulation, "varp"), (PivotAggregation.Median, "median"));
    private readonly TokenMap<ValueDisplayMode> _references = new(ValueDisplayMode.Normal, "none",
        (ValueDisplayMode.PercentOfTotal, "total-percentage"), (ValueDisplayMode.PercentOfRow, "row-percentage"),
        (ValueDisplayMode.PercentOfColumn, "column-percentage"), (ValueDisplayMode.RunningTotal, "running-total"),
        (ValueDisplayMode.DifferenceFrom, "member-difference"),
        (ValueDisplayMode.PercentDifferenceFrom, "member-percentage-difference"), (ValueDisplayMode.Index, "index"));
    private readonly XNamespace _pivot = "urn:pulseoffice:pivot";
    private readonly TokenMap<ValueDisplayMode> _extendedReferences = new(ValueDisplayMode.Normal, "none",
        (ValueDisplayMode.PercentOfParent, "parent-percentage"), (ValueDisplayMode.PercentOfParentRow, "parent-row-percentage"), (ValueDisplayMode.PercentOfParentColumn, "parent-column-percentage"),
        (ValueDisplayMode.PercentRunningTotal, "running-total-percentage"),
        (ValueDisplayMode.RankAscending, "rank-ascending"), (ValueDisplayMode.RankDescending, "rank-descending"));
    private readonly TokenMap<PivotLabelFilterKind> _labelKinds = new(PivotLabelFilterKind.Equal, "equal",
        (PivotLabelFilterKind.NotEqual, "not-equal"), (PivotLabelFilterKind.BeginsWith, "begins-with"),
        (PivotLabelFilterKind.NotBeginsWith, "not-begins-with"), (PivotLabelFilterKind.EndsWith, "ends-with"),
        (PivotLabelFilterKind.NotEndsWith, "not-ends-with"), (PivotLabelFilterKind.Contains, "contains"),
        (PivotLabelFilterKind.NotContains, "not-contains"), (PivotLabelFilterKind.GreaterThan, "greater"),
        (PivotLabelFilterKind.GreaterThanOrEqual, "greater-equal"), (PivotLabelFilterKind.LessThan, "less"),
        (PivotLabelFilterKind.LessThanOrEqual, "less-equal"), (PivotLabelFilterKind.Between, "between"),
        (PivotLabelFilterKind.NotBetween, "not-between"));
    private readonly TokenMap<PivotValueFilterKind> _valueKinds = new(PivotValueFilterKind.Equal, "equal",
        (PivotValueFilterKind.NotEqual, "not-equal"), (PivotValueFilterKind.GreaterThan, "greater"),
        (PivotValueFilterKind.GreaterThanOrEqual, "greater-equal"), (PivotValueFilterKind.LessThan, "less"),
        (PivotValueFilterKind.LessThanOrEqual, "less-equal"), (PivotValueFilterKind.Between, "between"),
        (PivotValueFilterKind.NotBetween, "not-between"));
    private readonly TokenMap<DateGrouping> _dateParts = OdfPivotLevelReader.CreateDateParts();

    public IReadOnlySet<PivotAggregation> WrittenAggregations { get; } = new HashSet<PivotAggregation>
    {
        PivotAggregation.Sum, PivotAggregation.Count, PivotAggregation.CountNumbers, PivotAggregation.Average,
        PivotAggregation.Max, PivotAggregation.Min, PivotAggregation.Product, PivotAggregation.StandardDeviation,
        PivotAggregation.StandardDeviationPopulation, PivotAggregation.Variance, PivotAggregation.VariancePopulation,
        PivotAggregation.Median,
    };

    public IReadOnlySet<ValueDisplayMode> WrittenDisplayModes { get; } = new HashSet<ValueDisplayMode>
    {
        ValueDisplayMode.Normal, ValueDisplayMode.PercentOfTotal, ValueDisplayMode.PercentOfRow,
        ValueDisplayMode.PercentOfColumn, ValueDisplayMode.RunningTotal, ValueDisplayMode.DifferenceFrom,
        ValueDisplayMode.PercentDifferenceFrom, ValueDisplayMode.Index, ValueDisplayMode.PercentOfParent,
        ValueDisplayMode.PercentRunningTotal, ValueDisplayMode.RankAscending, ValueDisplayMode.RankDescending,
        ValueDisplayMode.PercentOfParentColumn, ValueDisplayMode.PercentOfParentRow,
    };

    public XElement? Build(Workbook workbook)
    {
        ArgumentNullException.ThrowIfNull(workbook);

        if (workbook.Pivots.Count == 0) return null;

        var container = new XElement(Namespaces.Table + "data-pilot-tables");

        foreach (var pivot in workbook.Pivots)
        {
            var element = new XElement(Namespaces.Table + "data-pilot-table",
                new XAttribute(Namespaces.Table + "name", pivot.Name),
                new XAttribute(Namespaces.Table + "application-data", pivot.Id),
                new XAttribute(Namespaces.Table + "target-range-address", TargetOf(pivot)),
                new XAttribute(Namespaces.Table + "grand-total", GrandTotal(pivot)),
                new XAttribute(Namespaces.Table + "show-filter-button", "false"),
                new XAttribute(Namespaces.Table + "drill-down-on-double-click", "false"),
                pivot.ExternalSource is null
                    ? new XElement(Namespaces.Table + "source-cell-range",
                        new XAttribute(Namespaces.Table + "cell-range-address", _ranges.Write(pivot.SourceSheet, pivot.SourceRange)),
                        pivot.SourceTable is { } table
                            ? new object[] { new XAttribute(XNamespace.Xmlns + "pulsepivot", _pivot.NamespaceName), new XAttribute(_pivot + "source-table", table) }
                            : null)
                    : _external.BuildSource(pivot));

            var placed = pivot.Fields
                .Where(field => (field.Area != PivotArea.Unused || field.ExcludedValues.Count > 0) && !field.IsCalculated)
                .OrderBy(field => field.Area)
                .ThenBy(field => field.AreaOrder);

            var names = new OdfPivotLevelNames(pivot);
            foreach (var field in placed) element.Add(BuildField(pivot, field, BaseFieldOf(pivot, field) is { } baseField ? names.Of(baseField) : null, names, workbook.Calculation));
            AddDataLayoutField(element, pivot);
            foreach (var range in pivot.DateRanges)
                element.Add(new XElement(_pivot + "date-range",
                    new XAttribute(XNamespace.Xmlns + "pulsepivot", _pivot.NamespaceName),
                    new XAttribute(_pivot + "name", range.SourceName),
                    new XAttribute(_pivot + "first", range.First.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
                    new XAttribute(_pivot + "last", range.Last.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))));
            element.Add(BuildCalculated(pivot));
            if (pivot.ExternalSource is { } external) element.Add(_external.BuildCache(external));

            container.Add(element);
        }

        return container;
    }

    private void AddDataLayoutField(XElement element, PivotDefinition pivot)
    {
        if (pivot.In(PivotArea.Value).Count() < 2) return;
        var area = pivot.ValuesAxis == PivotValuesAxis.Row ? PivotArea.Row : PivotArea.Column;
        var layout = new XElement(Namespaces.Table + "data-pilot-field",
            new XAttribute(Namespaces.Table + "source-field-name", string.Empty),
            new XAttribute(Namespaces.Table + "is-data-layout-field", "true"),
            new XAttribute(Namespaces.Table + "orientation", _areas.Token(area)),
            new XAttribute(Namespaces.Table + "function", "auto"));
        var fields = element.Elements(Namespaces.Table + "data-pilot-field").ToList();
        var same = fields.Where(field => field.Attribute(Namespaces.Table + "orientation")?.Value == _areas.Token(area)).ToList();
        var position = pivot.ValuesPositionIn(area);
        if (position < same.Count) same[position].AddBeforeSelf(layout);
        else if (same.Count > 0) same[^1].AddAfterSelf(layout);
        else if (fields.Count > 0) fields[^1].AddAfterSelf(layout);
        else element.Add(layout);
    }

    private IEnumerable<XElement> BuildCalculated(PivotDefinition pivot)
    {
        var values = pivot.In(PivotArea.Value).ToList();
        foreach (var field in pivot.Fields.Where(candidate => candidate.IsCalculated))
        {
            var calculated = new XElement(_pivot + "calculated-field",
                new XAttribute(XNamespace.Xmlns + "pulsepivot", _pivot.NamespaceName),
                new XAttribute(_pivot + "name", field.SourceName),
                new XAttribute(_pivot + "formula", field.Formula!),
                new XAttribute(_pivot + "orientation", field.Area == PivotArea.Value ? "data" : "hidden"),
                new XAttribute(_pivot + "function", _aggregations.Token(field.Aggregation)));
            if (field.Area == PivotArea.Value)
                calculated.Add(new XAttribute(_pivot + "position", values.IndexOf(field).ToString(CultureInfo.InvariantCulture)));
            if (field.DisplayName is { Length: > 0 } label) calculated.Add(new XAttribute(_pivot + "display-name", label));
            if (field.NumberFormat is { Length: > 0 } format) calculated.Add(new XAttribute(_pivot + "number-format", format));
            yield return calculated;
        }
    }

    private List<PivotField> WithCalculated(XElement element, List<PivotField> fields)
    {
        var calculated = element.Elements(_pivot + "calculated-field")
            .Where(xml => xml.Attribute(_pivot + "name")?.Value is { Length: > 0 } && xml.Attribute(_pivot + "formula")?.Value is { Length: > 0 })
            .Select(xml => (Position: int.TryParse(xml.Attribute(_pivot + "position")?.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var at) ? at : int.MaxValue,
                Field: new PivotField
                {
                    SourceName = xml.Attribute(_pivot + "name")!.Value,
                    SourceColumnIndex = -1,
                    Formula = xml.Attribute(_pivot + "formula")!.Value,
                    Area = xml.Attribute(_pivot + "orientation")?.Value == "data" ? PivotArea.Value : PivotArea.Unused,
                    Aggregation = Aggregation(xml.Attribute(_pivot + "function")?.Value),
                    DisplayName = xml.Attribute(_pivot + "display-name")?.Value,
                    NumberFormat = xml.Attribute(_pivot + "number-format")?.Value,
                }))
            .ToList();
        if (calculated.Count == 0) return fields;

        var result = new List<PivotField>(fields);
        var regular = new Queue<int>(Enumerable.Range(0, result.Count).Where(at => result[at].Area == PivotArea.Value).OrderBy(at => result[at].AreaOrder));
        var pending = calculated.Where(entry => entry.Field.Area == PivotArea.Value).OrderBy(entry => entry.Position).ToList();
        var slot = 0;
        var added = new List<PivotField>();
        while (regular.Count > 0 || pending.Count > 0)
        {
            if (pending.Count > 0 && (regular.Count == 0 || pending[0].Position <= slot))
            {
                added.Add(pending[0].Field with { AreaOrder = slot });
                pending.RemoveAt(0);
            }
            else
            {
                var at = regular.Dequeue();
                result[at] = result[at] with { AreaOrder = slot };
            }
            slot++;
        }
        return [.. result, .. added, .. calculated.Where(entry => entry.Field.Area != PivotArea.Value).Select(entry => entry.Field)];
    }

    private XElement BuildField(PivotDefinition pivot, PivotField field, string? baseField, OdfPivotLevelNames names, CalculationSettings calendar)
    {
        var isValue = field.Area == PivotArea.Value;
        var element = new XElement(Namespaces.Table + "data-pilot-field",
            new XAttribute(Namespaces.Table + "source-field-name", names.Of(field)),
            new XAttribute(Namespaces.Table + "orientation", _areas.Token(field.Area)),
            new XAttribute(Namespaces.Table + "function", isValue ? _aggregations.Token(field.Aggregation) : "auto"));

        if (field.DisplayName is { Length: > 0 } label) element.Add(new XAttribute(TableOoo + "display-name", label));

        if (!isValue) element.Add(BuildLevel(pivot, field));

        if (isValue && field.NumberFormat is { Length: > 0 } format)
            element.Add(new XAttribute(XNamespace.Xmlns + "pulsepivot", _pivot.NamespaceName), new XAttribute(_pivot + "number-format", format));

        var extended = _extendedReferences.Token(field.DisplayMode);
        if (isValue && field.DisplayMode != ValueDisplayMode.Normal && extended != "none")
        {
            if (element.Attribute(XNamespace.Xmlns + "pulsepivot") is null)
                element.Add(new XAttribute(XNamespace.Xmlns + "pulsepivot", _pivot.NamespaceName));
            element.Add(new XAttribute(_pivot + "display", extended));
            if (baseField is not null) element.Add(new XAttribute(_pivot + "base-field", baseField));
        }

        if (isValue && field.DisplayMode != ValueDisplayMode.Normal && extended == "none" && WrittenDisplayModes.Contains(field.DisplayMode))
        {
            var reference = new XElement(Namespaces.Table + "data-pilot-field-reference",
                new XAttribute(Namespaces.Table + "field-name", baseField ?? string.Empty),
                new XAttribute(Namespaces.Table + "type", _references.Token(field.DisplayMode)));
            if (field.DisplayMode is ValueDisplayMode.DifferenceFrom or ValueDisplayMode.PercentDifferenceFrom)
                reference.Add(MemberOf(field.BaseItem));
            element.Add(reference);
        }

        if (!isValue && Grouping(pivot, field, names, calendar) is { } groups) element.Add(groups);

        return element;
    }

    private object[] MemberOf(PivotBaseItem item) => item.Kind switch
    {
        PivotBaseItemKind.Next => [new XAttribute(Namespaces.Table + "member-type", "next")],
        PivotBaseItemKind.Named when item.Key is { } key =>
            [new XAttribute(Namespaces.Table + "member-type", "named"), new XAttribute(Namespaces.Table + "member-name", PivotValues.NameOf(key))],
        _ => [new XAttribute(Namespaces.Table + "member-type", "previous")],
    };

    private PivotBaseItem BaseItemOf(XElement? reference)
    {
        var type = reference?.Attribute(Namespaces.Table + "member-type")?.Value;
        var name = reference?.Attribute(Namespaces.Table + "member-name")?.Value;
        return type switch
        {
            "next" => PivotBaseItem.Next,
            "named" when name is not null => PivotBaseItem.Named(name),
            _ => PivotBaseItem.Previous,
        };
    }

    private PivotField? BaseFieldOf(PivotDefinition pivot, PivotField field)
    {
        var axes = pivot.In(PivotArea.Row).Concat(pivot.In(PivotArea.Column)).ToList();
        return axes.FirstOrDefault(axis => string.Equals(axis.Label, field.BaseField, StringComparison.Ordinal))
            ?? axes.FirstOrDefault(axis => string.Equals(axis.SourceName, field.BaseField, StringComparison.Ordinal))
            ?? axes.FirstOrDefault();
    }

    private ValueDisplayMode DisplayModeOf(XElement field, XElement? reference)
    {
        var extended = _extendedReferences.Value(field.Attribute(_pivot + "display")?.Value);
        return extended != ValueDisplayMode.Normal ? extended : _references.Value(reference?.Attribute(Namespaces.Table + "type")?.Value);
    }

    private string? BaseNameOf(XElement field, XElement? reference)
    {
        if (field.Attribute(_pivot + "base-field")?.Value is { Length: > 0 } extended) return extended;
        if (reference is null || reference.Attribute(Namespaces.Table + "type")?.Value is null or "none") return null;
        return reference.Attribute(Namespaces.Table + "field-name")?.Value is { Length: > 0 } name ? name : null;
    }

    private XElement BuildLevel(PivotDefinition pivot, PivotField field)
    {
        var level = new XElement(Namespaces.Table + "data-pilot-level",
            new XAttribute(Namespaces.Table + "show-empty", field.ShowItemsWithNoData ? "true" : "false"),
            new XAttribute(Namespaces.Calcext + "repeat-item-labels", pivot.RepeatItemLabels ? "true" : "false"));

        if (field.ShowSubtotals)
            level.Add(new XElement(Namespaces.Table + "data-pilot-subtotals",
                new XElement(Namespaces.Table + "data-pilot-subtotal", new XAttribute(Namespaces.Table + "function", "auto"))));

        if (field.ExcludedValues.Count > 0 || field.CollapsedItems.Count > 0)
        {
            var hidden = field.ExcludedValues.Select(key => _items.NameOf(field, key)).ToHashSet(StringComparer.Ordinal);
            var collapsed = field.CollapsedItems.Select(key => _items.NameOf(field, key)).ToHashSet(StringComparer.Ordinal);
            level.Add(new XElement(Namespaces.Table + "data-pilot-members",
                hidden.Union(collapsed, StringComparer.Ordinal).Select(value => new XElement(Namespaces.Table + "data-pilot-member",
                    new XAttribute(Namespaces.Table + "name", value),
                    new XAttribute(Namespaces.Table + "display", hidden.Contains(value) ? "false" : "true"),
                    new XAttribute(Namespaces.Table + "show-details", collapsed.Contains(value) ? "false" : "true")))));
        }

        var values = pivot.In(PivotArea.Value).ToList();
        if (field.TopFilter is { Count: > 0 } top && top.ValueField >= 0 && top.ValueField < values.Count)
            level.Add(new XElement(Namespaces.Table + "data-pilot-display-info",
                new XAttribute(Namespaces.Table + "enabled", "true"),
                new XAttribute(Namespaces.Table + "data-field", values[top.ValueField].SourceName),
                new XAttribute(Namespaces.Table + "member-count", top.Count.ToString(CultureInfo.InvariantCulture)),
                new XAttribute(Namespaces.Table + "display-member-mode", top.FromBottom ? "from-bottom" : "from-top")));

        if (field.LabelFilter is { } label)
        {
            level.Add(new XAttribute(XNamespace.Xmlns + "pulsepivot", _pivot.NamespaceName),
                new XAttribute(_pivot + "label-filter", _labelKinds.Token(label.Kind)),
                new XAttribute(_pivot + "label-value", label.Value));
            if (label.Second is { } second) level.Add(new XAttribute(_pivot + "label-second", second));
        }

        if (field.ValueFilter is { } valueFilter && valueFilter.ValueField >= 0 && valueFilter.ValueField < values.Count)
        {
            if (level.Attribute(XNamespace.Xmlns + "pulsepivot") is null) level.Add(new XAttribute(XNamespace.Xmlns + "pulsepivot", _pivot.NamespaceName));
            level.Add(new XAttribute(_pivot + "value-filter", _valueKinds.Token(valueFilter.Kind)),
                new XAttribute(_pivot + "value-field", values[valueFilter.ValueField].SourceName),
                new XAttribute(_pivot + "value", valueFilter.Value.ToString("R", CultureInfo.InvariantCulture)));
            if (valueFilter.Second is { } upper) level.Add(new XAttribute(_pivot + "value-second", upper.ToString("R", CultureInfo.InvariantCulture)));
        }

        var sort = new XElement(Namespaces.Table + "data-pilot-sort-info",
            new XAttribute(Namespaces.Table + "sort-mode", field.SortByValue is { } byValue && byValue >= 0 && byValue < values.Count ? "data" : "name"),
            new XAttribute(Namespaces.Table + "order", field.SortDescending ? "descending" : "ascending"));
        if (field.SortByValue is { } sortIndex && sortIndex >= 0 && sortIndex < values.Count)
            sort.Add(new XAttribute(Namespaces.Table + "data-field", values[sortIndex].SourceName));
        level.Add(sort);

        var layout = new XElement(Namespaces.Table + "data-pilot-layout-info",
            new XAttribute(Namespaces.Table + "add-empty-lines", pivot.InsertBlankRows && field.Area == PivotArea.Row ? "true" : "false"),
            new XAttribute(Namespaces.Table + "layout-mode", pivot.Layout == PivotLayout.Tabular ? "tabular-layout" : "outline-subtotals-top"));
        if (pivot.Layout == PivotLayout.Compact) layout.Add(new XAttribute(Namespaces.Loext + "layout-mode", "compact-layout"));
        level.Add(layout);

        return level;
    }

    private XElement? Grouping(PivotDefinition pivot, PivotField field, OdfPivotLevelNames names, CalculationSettings calendar)
    {
        var over = names.BaseOf(field) is { } known ? new XAttribute(Namespaces.Table + "source-field-name", known) : null;
        if (field.DateGrouping != DateGrouping.None)
            return new XElement(Namespaces.Table + "data-pilot-groups",
                over,
                new XAttribute(XNamespace.Xmlns + "pulsepivot", _pivot.NamespaceName),
                new XAttribute(_pivot + "date-items", field.DatePartOnly ? "part" : "calendar"),
                new XAttribute(Namespaces.Table + "date-start", field.GroupBounds?.Start is { } first ? calendar.DateOf(first).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : "auto"),
                new XAttribute(Namespaces.Table + "date-end", field.GroupBounds?.End is { } last ? calendar.DateOf(last).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : "auto"),
                new XAttribute(Namespaces.Table + "step", "0"),
                new XAttribute(Namespaces.Table + "grouped-by", _dateParts.Token(field.DateGrouping)));

        if (field.ManualGroups.Count > 0)
            return new XElement(Namespaces.Table + "data-pilot-groups",
                new XAttribute(Namespaces.Table + "source-field-name", names.BaseOf(field) ?? field.SourceName),
                names.GroupsOver(pivot, field).Select(group => new XElement(Namespaces.Table + "data-pilot-group",
                    new XAttribute(Namespaces.Table + "name", group.Name),
                    group.Items.Select(PivotValues.NameOf).Distinct(StringComparer.Ordinal).Select(item => new XElement(Namespaces.Table + "data-pilot-group-member",
                        new XAttribute(Namespaces.Table + "name", item))))));

        return field.NumericGroupInterval is { } interval and > 0
            ? new XElement(Namespaces.Table + "data-pilot-groups",
                over,
                new XAttribute(Namespaces.Table + "start", field.GroupBounds?.Start is { } start ? start.ToString("R", CultureInfo.InvariantCulture) : "auto"),
                new XAttribute(Namespaces.Table + "end", field.GroupBounds?.End is { } end ? end.ToString("R", CultureInfo.InvariantCulture) : "auto"),
                new XAttribute(Namespaces.Table + "step", interval.ToString("R", CultureInfo.InvariantCulture)))
            : null;
    }

    public OdfPivotReadReport Read(XElement content, Workbook workbook)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(workbook);

        var passwords = 0;
        var filtered = 0;
        foreach (var element in content.Descendants(Namespaces.Table + "data-pilot-table"))
        {
            var target = element.Attribute(Namespaces.Table + "target-range-address")?.Value;
            if (target is null || _ranges.Read(target) is not { } targetRange) continue;

            OdfPivotExternalRead? external = null;
            (string Sheet, CellRange Range) sourceRange;
            List<string> headers;
            if (_external.IsExternal(element))
            {
                if ((external = _external.Read(element)) is null) continue;
                if (external.DroppedPassword) passwords++;
                sourceRange = (external.Sheet, external.Range);
                headers = [.. external.Source.Cache.Headers];
            }
            else
            {
                var source = element.Element(Namespaces.Table + "source-cell-range")?.Attribute(Namespaces.Table + "cell-range-address")?.Value;
                if (source is null || _ranges.Read(source) is not { } local) continue;
                if (element.Element(Namespaces.Table + "source-cell-range")?.Element(Namespaces.Table + "filter")?.Descendants(Namespaces.Table + "filter-condition").Any() == true) filtered++;
                sourceRange = local;
                headers = Headers(workbook, local.Sheet, local.Range);
            }

            var fields = new List<PivotField>();
            var placed = new List<XElement>();
            var levels = new OdfPivotLevelReader(element, headers, _pivot, workbook.Calculation);
            var order = new Dictionary<PivotArea, int>();
            var layout = PivotLayout.Tabular;
            var repeat = false;
            var blankRows = false;
            var valuesAxis = PivotValuesAxis.Column;
            int? valuesAt = null;

            foreach (var field in element.Elements(Namespaces.Table + "data-pilot-field"))
            {
                if (field.Attribute(Namespaces.Table + "is-data-layout-field")?.Value == "true")
                {
                    var layoutArea = _areas.Value(field.Attribute(Namespaces.Table + "orientation")?.Value);
                    if (layoutArea is not (PivotArea.Row or PivotArea.Column)) continue;
                    valuesAxis = layoutArea == PivotArea.Row ? PivotValuesAxis.Row : PivotValuesAxis.Column;
                    valuesAt = order.TryGetValue(layoutArea, out var before) ? before : 0;
                    continue;
                }

                var name = field.Attribute(Namespaces.Table + "source-field-name")?.Value;
                if (name is null) continue;

                var area = _areas.Value(field.Attribute(Namespaces.Table + "orientation")?.Value);
                if (area == PivotArea.Unused && !field.Descendants(Namespaces.Table + "data-pilot-member").Any(member => member.Attribute(Namespaces.Table + "display")?.Value == "false")) continue;

                order.TryGetValue(area, out var position);
                order[area] = position + 1;

                var level = field.Element(Namespaces.Table + "data-pilot-level");
                var reference = field.Element(Namespaces.Table + "data-pilot-field-reference");
                var layoutInfo = level?.Element(Namespaces.Table + "data-pilot-layout-info");
                if (layoutInfo is not null) layout = Layout(layoutInfo);
                if (level?.Attribute(Namespaces.Calcext + "repeat-item-labels")?.Value == "true") repeat = true;

                var source = area == PivotArea.Value ? name : levels.SourceOf(name);
                var grouped = area == PivotArea.Value ? null : levels.Of(field);
                IReadOnlyCollection<string> Members(string attribute) => level?.Element(Namespaces.Table + "data-pilot-members")?
                    .Elements(Namespaces.Table + "data-pilot-member")
                    .Where(member => member.Attribute(Namespaces.Table + attribute)?.Value == "false")
                    .Select(member => member.Attribute(Namespaces.Table + "name")?.Value)
                    .OfType<string>()
                    .SelectMany(member => _items.KeysOf(grouped?.DateGrouping ?? DateGrouping.None, grouped?.DatePartOnly == true, member))
                    .ToHashSet() ?? [];

                placed.Add(field);
                fields.Add(new PivotField
                {
                    SourceName = source,
                    DisplayName = field.Attribute(TableOoo + "display-name")?.Value ?? (source == name ? null : name),
                    SourceColumnIndex = Math.Max(headers.IndexOf(source), 0),
                    Area = area,
                    AreaOrder = position,
                    Aggregation = Aggregation(field.Attribute(Namespaces.Table + "function")?.Value),
                    DisplayMode = DisplayModeOf(field, reference),
                    BaseField = area == PivotArea.Value ? BaseNameOf(field, reference) : null,
                    BaseItem = area == PivotArea.Value ? BaseItemOf(reference) : PivotBaseItem.Previous,
                    NumberFormat = area == PivotArea.Value ? field.Attribute(_pivot + "number-format")?.Value : null,
                    ShowSubtotals = level is null || Subtotals(level),
                    ShowItemsWithNoData = level?.Attribute(Namespaces.Table + "show-empty")?.Value == "true",
                    SortDescending = level?.Element(Namespaces.Table + "data-pilot-sort-info")?
                        .Attribute(Namespaces.Table + "order")?.Value == "descending",
                    ExcludedValues = Members("display"),
                    CollapsedItems = Members("show-details"),
                    DateGrouping = grouped?.DateGrouping ?? DateGrouping.None,
                    DatePartOnly = grouped?.DatePartOnly == true,
                    NumericGroupInterval = grouped?.NumericGroupInterval,
                    GroupBounds = grouped?.Bounds,
                    ManualGroups = grouped?.ManualGroups ?? [],
                    LabelFilter = LabelFilterOf(level),
                });
                if (layoutInfo?.Attribute(Namespaces.Table + "add-empty-lines")?.Value == "true") blankRows = true;
            }

            fields = Ranked(placed, WithCalculated(element, fields));
            if (fields.Count == 0) continue;

            var grand = element.Attribute(Namespaces.Table + "grand-total")?.Value ?? "both";

            workbook.Pivots.Add(new PivotDefinition
            {
                Id = element.Attribute(Namespaces.Table + "application-data")?.Value
                    ?? Guid.NewGuid().ToString("N"),
                Name = element.Attribute(Namespaces.Table + "name")?.Value ?? "Pivot",
                SourceSheet = sourceRange.Sheet,
                SourceRange = sourceRange.Range,
                SourceTable = external is null ? element.Element(Namespaces.Table + "source-cell-range")?.Attribute(_pivot + "source-table")?.Value : null,
                ExternalSource = external?.Source,
                DestinationSheet = targetRange.Sheet,
                Destination = targetRange.Range.Start,
                Fields = fields,
                OutputRange = targetRange.Range,
                Layout = layout,
                RepeatItemLabels = repeat,
                InsertBlankRows = blankRows,
                ValuesAxis = valuesAxis,
                ValuesPosition = valuesAt is { } at && at < fields.Count(field => field.Area == (valuesAxis == PivotValuesAxis.Row ? PivotArea.Row : PivotArea.Column)) ? at : null,
                DateRanges = levels.DateRanges(),
                ShowGrandTotalRows = grand is "both" or "column",
                ShowGrandTotalColumns = grand is "both" or "row",
            });
        }
        return new OdfPivotReadReport(passwords, filtered);
    }

    private List<PivotField> Ranked(List<XElement> placed, List<PivotField> fields)
    {
        var values = fields.Where(field => field.Area == PivotArea.Value).OrderBy(field => field.AreaOrder).ToList();
        int? ValueIndex(string? name)
        {
            if (name is null) return null;
            var index = values.FindIndex(field => string.Equals(field.SourceName, name, StringComparison.Ordinal));
            return index >= 0 ? index : null;
        }

        var result = new List<PivotField>(fields);
        for (var at = 0; at < placed.Count; at++)
        {
            var xml = placed[at];
            if (result[at].Area is PivotArea.Value) continue;

            var level = xml.Element(Namespaces.Table + "data-pilot-level");
            var sort = level?.Element(Namespaces.Table + "data-pilot-sort-info");
            var display = level?.Element(Namespaces.Table + "data-pilot-display-info");
            var byValue = sort?.Attribute(Namespaces.Table + "sort-mode")?.Value == "data"
                ? ValueIndex(sort.Attribute(Namespaces.Table + "data-field")?.Value)
                : null;
            PivotTopFilter? top = null;
            if (display?.Attribute(Namespaces.Table + "enabled")?.Value == "true"
                && ValueIndex(display.Attribute(Namespaces.Table + "data-field")?.Value) is { } topField
                && int.TryParse(display.Attribute(Namespaces.Table + "member-count")?.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var count)
                && count > 0)
                top = new PivotTopFilter(count, topField, display.Attribute(Namespaces.Table + "display-member-mode")?.Value == "from-bottom");
            PivotValueFilter? valueFilter = null;
            if (level?.Attribute(_pivot + "value-filter")?.Value is { } kind
                && ValueIndex(level.Attribute(_pivot + "value-field")?.Value) is { } valueField
                && double.TryParse(level.Attribute(_pivot + "value")?.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var threshold))
                valueFilter = new PivotValueFilter(_valueKinds.Value(kind), valueField, threshold,
                    double.TryParse(level.Attribute(_pivot + "value-second")?.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var upper) ? upper : null);
            result[at] = result[at] with { SortByValue = byValue, TopFilter = top, ValueFilter = valueFilter };
        }
        return result;
    }

    private PivotLabelFilter? LabelFilterOf(XElement? level) =>
        level?.Attribute(_pivot + "label-filter")?.Value is { } kind && level.Attribute(_pivot + "label-value")?.Value is { } value
            ? new PivotLabelFilter(_labelKinds.Value(kind), value, level.Attribute(_pivot + "label-second")?.Value)
            : null;

    private PivotAggregation Aggregation(string? token) => token is null or "auto" ? PivotAggregation.Sum : _aggregations.Value(token);

    private bool Subtotals(XElement level) =>
        level.Element(Namespaces.Table + "data-pilot-subtotals")?
            .Elements(Namespaces.Table + "data-pilot-subtotal")
            .Any(subtotal => subtotal.Attribute(Namespaces.Table + "function")?.Value != "none") ?? false;

    private PivotLayout Layout(XElement info) =>
        info.Attribute(Namespaces.Loext + "layout-mode")?.Value == "compact-layout" ? PivotLayout.Compact
        : info.Attribute(Namespaces.Table + "layout-mode")?.Value == "tabular-layout" ? PivotLayout.Tabular
        : PivotLayout.Outline;

    private string GrandTotal(PivotDefinition pivot) => (pivot.ShowGrandTotalColumns, pivot.ShowGrandTotalRows) switch
    {
        (true, true) => "both",
        (true, false) => "row",
        (false, true) => "column",
        _ => "none",
    };

    private string TargetOf(PivotDefinition pivot) =>
        _ranges.Write(pivot.DestinationSheet, pivot.OutputRange ?? new CellRange(pivot.Destination, pivot.Destination));

    private List<string> Headers(Workbook workbook, string sheetName, CellRange range) =>
        workbook.FindSheet(sheetName) is not { } sheet
            ? []
            : [.. Enumerable.Range(range.Start.Column, range.End.Column - range.Start.Column + 1)
                .Select(column => sheet.GetValue(new CellAddress(range.Start.Row, column)).ToString())];
}

public sealed record OdfPivotReadReport(int ServicePasswords, int SourceFilters);
