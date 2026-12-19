using PulseOffice.Charts;

namespace PulseOffice.UI.Controls.Charts;

public sealed record ChartEditSource
{
    public required Func<ChartDefinition, ChartData> Data { get; init; }

    public required System.Globalization.CultureInfo Culture { get; init; }

    public bool DataLayoutEditable { get; init; } = true;

    public Func<string, bool>? RangeValidator { get; init; }

    public PulseOffice.UI.Controls.References.IReferencePicker? RangePicker { get; init; }

    public ChartSeriesRangeEditing? SeriesRanges { get; init; }

    public Func<ChartDefinition, string?> ShownRange { get; init; } = chart => chart.SourceRange;

    public Func<ChartDefinition, ChartDefinition> Settle { get; init; } = chart => chart;
}

