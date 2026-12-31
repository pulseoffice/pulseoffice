using PulseOffice.Sheets.Addressing;

namespace PulseOffice.Sheets.Pivot;

public enum PivotArea { Unused, Row, Column, Value, Filter }

public enum PivotAggregation
{
    Sum, Count, CountNumbers, Average, Max, Min, Product,
    StandardDeviation, StandardDeviationPopulation,
    Variance, VariancePopulation,
    Median, First, Last, DistinctCount,
}

public enum ValueDisplayMode
{
    Normal,
    PercentOfTotal, PercentOfRow, PercentOfColumn, PercentOfParent,
    DifferenceFrom, PercentDifferenceFrom,
    RunningTotal, PercentRunningTotal,
    RankAscending, RankDescending,
    Index,
    PercentOfParentColumn,
    PercentOfParentRow,
}

public enum PivotBaseItemKind { Previous, Next, Named }

public sealed record PivotBaseItem(PivotBaseItemKind Kind, string? Key = null)
{
    public static readonly PivotBaseItem Previous = new(PivotBaseItemKind.Previous);

    public static readonly PivotBaseItem Next = new(PivotBaseItemKind.Next);

    public static PivotBaseItem Named(string key) => new(PivotBaseItemKind.Named, key);
}

public enum DateGrouping { None, Seconds, Minutes, Hours, Days, Months, Quarters, Years }

public sealed record PivotField
{
    public required string SourceName { get; init; }
    public string? DisplayName { get; init; }
    public required int SourceColumnIndex { get; init; }

    public PivotArea Area { get; init; } = PivotArea.Unused;
    public int AreaOrder { get; init; }

    public PivotAggregation Aggregation { get; init; } = PivotAggregation.Sum;
    public ValueDisplayMode DisplayMode { get; init; } = ValueDisplayMode.Normal;
    public string? BaseField { get; init; }
    public PivotBaseItem BaseItem { get; init; } = PivotBaseItem.Previous;
    public string? NumberFormat { get; init; }

    public DateGrouping DateGrouping { get; init; } = DateGrouping.None;

    public bool DatePartOnly { get; init; }

    public double? NumericGroupInterval { get; init; }

    public PivotGroupBounds? GroupBounds { get; init; }

    public bool ShowSubtotals { get; init; } = true;
    public bool ShowItemsWithNoData { get; init; }
    public bool SortDescending { get; init; }

    public IReadOnlyCollection<string> ExcludedValues { get; init; } = [];

    public IReadOnlyCollection<string> CollapsedItems { get; init; } = [];

    public int? SortByValue { get; init; }
    public PivotTopFilter? TopFilter { get; init; }
    public PivotLabelFilter? LabelFilter { get; init; }
    public PivotValueFilter? ValueFilter { get; init; }

    public IReadOnlyList<PivotItemGroup> ManualGroups { get; init; } = [];

    public string? Formula { get; init; }

    public bool IsGrouped => DateGrouping != DateGrouping.None || NumericGroupInterval is not null || ManualGroups.Count > 0;

    public bool IsCalculated => Formula is not null;

    public string Label => DisplayName ?? SourceName;
}

public sealed record PivotGroupBounds(double? Start, double? End);

public sealed record PivotTopFilter(int Count, int ValueField, bool FromBottom = false);

public enum PivotLabelFilterKind
{
    Equal, NotEqual, BeginsWith, NotBeginsWith, EndsWith, NotEndsWith, Contains, NotContains,
    GreaterThan, GreaterThanOrEqual, LessThan, LessThanOrEqual, Between, NotBetween,
}

public sealed record PivotLabelFilter(PivotLabelFilterKind Kind, string Value, string? Second = null);

public enum PivotValueFilterKind
{
    Equal, NotEqual, GreaterThan, GreaterThanOrEqual, LessThan, LessThanOrEqual, Between, NotBetween,
}

public sealed record PivotValueFilter(PivotValueFilterKind Kind, int ValueField, double Value, double? Second = null);

public sealed record PivotItemGroup(string Name, IReadOnlyList<string> Items)
{
    public bool Equals(PivotItemGroup? other) =>
        other is not null && Name == other.Name && Items.SequenceEqual(other.Items);

    public override int GetHashCode() => HashCode.Combine(Name, Items.Count);
}

public sealed record PivotDateRange(string SourceName, DateOnly First, DateOnly Last);

public enum PivotLayout { Compact, Outline, Tabular }

public enum PivotValuesAxis { Column, Row }

public sealed record PivotDefinition
{
    public required string Id { get; init; }
    public required string Name { get; init; }

    public required string SourceSheet { get; init; }
    public required CellRange SourceRange { get; init; }

    public string? SourceQueryBindingId { get; init; }

    public string? SourceTable { get; init; }

    public PivotExternalSource? ExternalSource { get; init; }

    public bool IsExternal => ExternalSource is not null;

    public required CellAddress Destination { get; init; }
    public required string DestinationSheet { get; init; }

    public IReadOnlyList<PivotField> Fields { get; init; } = [];

    public IReadOnlyList<PivotDateRange> DateRanges { get; init; } = [];

    public PivotLayout Layout { get; init; } = PivotLayout.Compact;

    public PivotValuesAxis ValuesAxis { get; init; } = PivotValuesAxis.Column;

    public int? ValuesPosition { get; init; }

    public int ValuesPositionIn(PivotArea area) =>
        Math.Clamp(ValuesPosition ?? int.MaxValue, 0, In(area).Count(field => !field.IsCalculated));

    public bool ValuesOnRows => ValuesAxis == PivotValuesAxis.Row && In(PivotArea.Value).Skip(1).Any();

    public bool HasOwnValuesLevel => ValuesOnRows
        || In(PivotArea.Value).Skip(1).Any() && ValuesPositionIn(PivotArea.Column) < In(PivotArea.Column).Count();

    public bool SubtotalsAtTop => Layout != PivotLayout.Tabular;

    public bool ShowGrandTotalRows { get; init; } = true;
    public bool ShowGrandTotalColumns { get; init; } = true;
    public bool RepeatItemLabels { get; init; }
    public bool InsertBlankRows { get; init; }
    public bool AutoRefreshOnOpen { get; init; }

    public string? EmptyCellText { get; init; }

    public CellRange? OutputRange { get; init; }

    public IReadOnlyList<string> ShownValueCaptions { get; init; } = [];

    public string? ShownValuesCaption { get; init; }

    public string ShownCaptionOf(PivotField field) =>
        In(PivotArea.Value).ToList().IndexOf(field) is var index and >= 0 && index < ShownValueCaptions.Count ? ShownValueCaptions[index] : string.Empty;

    public IEnumerable<PivotField> In(PivotArea area) =>
        Fields.Where(f => f.Area == area).OrderBy(f => f.AreaOrder);

    public int PageRowCount => In(PivotArea.Filter).Any() ? In(PivotArea.Filter).Count() + 1 : 0;

    public bool IsValid => Fields.Any(f => f.Area == PivotArea.Value);
}
