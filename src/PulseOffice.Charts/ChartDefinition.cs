using PulseOffice.Document.Embedding;
using PulseOffice.Foundation.Modules;

namespace PulseOffice.Charts;

public sealed record ChartSeries(string Name, IReadOnlyList<double> Values)
{
    public string? ColorHex { get; init; }

    public string? FormatCode { get; init; }

    public IReadOnlyList<double>? Across { get; init; }
}

public sealed record ChartData(IReadOnlyList<string> Categories, IReadOnlyList<ChartSeries> Series)
{
    public static readonly ChartData Empty = new([], []);

    public ChartColourSet? Palette { get; init; }

    public bool OrdinalCategories { get; init; }

    public IReadOnlyList<IReadOnlyList<string>?>? LabelTexts { get; init; }

    public IReadOnlyList<string>? LabelTextsOf(int series) =>
        LabelTexts is { } texts && series >= 0 && series < texts.Count ? texts[series] : null;

    public IReadOnlyList<double>? XValues { get; init; }

    public string? XFormatCode { get; init; }

    public IReadOnlyList<IReadOnlyList<string>>? CategoryLevels { get; init; }

    public bool HasCategoryLevels => CategoryLevels is { Count: > 0 };

    public IReadOnlyList<ChartHiddenColumn>? HiddenColumns { get; init; }

    public IReadOnlyList<string>? MissingTables { get; init; }

    public bool LostTables => MissingTables is { Count: > 0 };

    public ChartData WithCategoryLevels(IReadOnlyList<IReadOnlyList<string>>? levels) =>
        levels is { Count: > 0 } && levels.All(level => level.Count == Categories.Count)
            ? this with { CategoryLevels = levels }
            : this with { CategoryLevels = null };

    public ChartHiddenColumn? HiddenColumn(int column) => HiddenColumns?.FirstOrDefault(hidden => hidden.Column == column);

    public bool IsEmpty => Series.Count == 0 || Series.All(s => s.Values.Count == 0);

    public ChartData WithoutGaps() =>
        Series.All(series => series.Values.All(double.IsFinite))
            ? this
            : this with { Series = [.. Series.Select(series => series with { Values = [.. series.Values.Select(value => double.IsFinite(value) ? value : 0)] })] };

    public double Minimum => IsEmpty ? 0 : Series.SelectMany(s => s.Values).Where(double.IsFinite).DefaultIfEmpty(0).Min();
    public double Maximum => IsEmpty ? 0 : Series.SelectMany(s => s.Values).Where(double.IsFinite).DefaultIfEmpty(0).Max();
}

public sealed record ChartHiddenColumn(int Column, IReadOnlyList<double> Values);

public sealed record ChartSeriesSource(string? Name, string? Values, string? Categories);

public sealed record ChartPivotSource(string PivotName)
{
    public int FormatId { get; init; }

    public bool ShowFieldButtons { get; init; } = true;
}

public enum LegendPosition { None, Right, Bottom, Top, Left }

public sealed record ChartDefinition : EmbeddedObject
{
    public required ChartType Type { get; init; }

    public required string SourceSheet { get; init; }
    public required string SourceRange { get; init; }

    public ChartData? InlineData { get; init; }

    public IReadOnlyList<ChartSeriesSource>? SeriesSources { get; init; }

    public ChartPivotSource? PivotSource { get; init; }

    public IReadOnlyList<IReadOnlyList<string>>? CategoryLevels { get; init; }

    public bool IsPivotChart => PivotSource is not null;

    public bool HasSeriesSources => SeriesSources is { Count: > 0 };

    public bool FirstRowIsHeader { get; init; } = true;

    public bool FirstColumnIsCategory { get; init; } = true;

    public bool SeriesInColumns { get; init; } = true;

    public IReadOnlyList<string>? SeriesNames { get; init; }

    public string? ExplicitSeriesName(int series) =>
        SeriesNames is { } names && series >= 0 && series < names.Count && !string.IsNullOrEmpty(names[series]) ? names[series] : null;

    public IReadOnlyList<string?>? SeriesColors { get; init; }

    public string? ExplicitSeriesColor(int series) =>
        SeriesColors is { } colors && series >= 0 && series < colors.Count && !string.IsNullOrEmpty(colors[series]) ? colors[series] : null;

    public string SeriesColor(int series, IChartPalette palette)
    {
        ArgumentNullException.ThrowIfNull(palette);
        return ExplicitSeriesColor(series) ?? palette.For(series);
    }

    public ChartData Themed(ChartData data, IChartPalette palette)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(palette);
        return data with { Palette = new ChartColourSet([.. palette.Colours]), Series = [.. data.Series.Select((series, index) => series with { ColorHex = SeriesColor(index, palette) })] };
    }

    public ChartData Coloured(ChartData data) =>
        SeriesColors is null
            ? data
            : data with { Series = [.. data.Series.Select((series, index) => ExplicitSeriesColor(index) is { } color ? series with { ColorHex = color } : series)] };

    public string? ChartTitle { get; init; }
    public string? CategoryAxisTitle { get; init; }
    public string? ValueAxisTitle { get; init; }

    public LegendPosition Legend { get; init; } = LegendPosition.Right;

    public bool ShowGridLines { get; init; } = true;

    public bool ShowDataLabels { get; init; }

    public ChartDataLabelOptions DataLabels { get; init; } = ChartDataLabelOptions.ValuesOnly;

    public ChartAxisScale CategoryAxis { get; init; } = ChartAxisScale.Automatic;

    public ChartAxisScale ValueAxis { get; init; } = ChartAxisScale.Automatic;

    public ChartAxisScale SecondaryValueAxis { get; init; } = ChartAxisScale.Automatic;

    public IReadOnlyList<ChartSeriesFormat?>? SeriesFormats { get; init; }

    public ChartSeriesFormat SeriesFormat(int series) =>
        SeriesFormats is { } formats && series >= 0 && series < formats.Count && formats[series] is { } format ? format : ChartSeriesFormat.Plain;

    public ChartSeriesFormat SeriesFormat(int series, ChartData data)
    {
        ArgumentNullException.ThrowIfNull(data);
        var format = SeriesFormat(series);
        return format.LabelCells is { } cells && data.LabelTextsOf(series) is { } texts ? format with { LabelCells = cells with { Texts = texts } } : format;
    }

    public bool HasSecondaryAxis => SeriesFormats?.Any(format => format?.SecondaryAxis == true) == true;

    public ChartDefinition WithSeriesFormat(int series, ChartSeriesFormat format)
    {
        var formats = new List<ChartSeriesFormat?>(SeriesFormats ?? []);
        while (formats.Count <= series) formats.Add(null);
        formats[series] = format.IsPlain ? null : format;
        return this with { SeriesFormats = formats.All(item => item is null) ? null : formats };
    }

    public ChartPointFormat PointFormat(int series, int point) => SeriesFormat(series).Point(point);

    public ChartDefinition WithPointFormat(int series, ChartPointFormat point) =>
        WithSeriesFormat(series, SeriesFormat(series).WithPoint(point));

    public string PointColor(int series, int point, string automatic) => PointFormat(series, point).ColorHex ?? automatic;

    public bool ThreeDimensional { get; init; }

    public ChartPieSplit PieSplit { get; init; } = ChartPieSplit.Automatic;

    public ChartStatisticalLayout Statistical { get; init; } = ChartStatisticalLayout.Automatic;

    public ChartStyleReference Style { get; init; } = ChartStyleReference.None;

    public int LineSeriesCount { get; init; } = 1;

    public IReadOnlyList<int>? LineSeriesIndices { get; init; }

    public IReadOnlyList<ChartType>? SeriesTypes { get; init; }

    public ChartType SeriesType(int series, int seriesCount) =>
        Type != ChartType.ColumnLine ? Type
        : SeriesTypes is { Count: > 0 } types ? series >= 0 && series < types.Count ? types[series] : ChartType.Column
        : DefaultCombinationLine(series, seriesCount) ? ChartType.Line : ChartType.Column;

    public bool IsAreaSeries(int series, int seriesCount) =>
        Type == ChartType.ColumnLine && SeriesType(series, seriesCount) is ChartType.Area or ChartType.StackedArea or ChartType.PercentStackedArea;

    public bool IsLineSeries(int series, int seriesCount) =>
        Type == ChartType.ColumnLine && SeriesType(series, seriesCount) is ChartType.Line or ChartType.SmoothLine or ChartType.SteppedLine or ChartType.StackedLine or ChartType.PercentStackedLine;

    public bool IsScatterSeries(int series, int seriesCount) =>
        Type == ChartType.ColumnLine && SeriesType(series, seriesCount) is ChartType.Scatter or ChartType.ScatterWithLines;

    public bool IsPlottedLine(int series, int seriesCount) => IsLineSeries(series, seriesCount) || IsScatterSeries(series, seriesCount);

    public string? CategoryReference =>
        SeriesSources is not { } sources ? null
        : sources.Where((source, index) => source.Categories is { Length: > 0 } && !IsScatterSeries(index, sources.Count)).Select(source => source.Categories).FirstOrDefault()
            ?? sources.Select(source => source.Categories).FirstOrDefault(text => text is { Length: > 0 });

    public int LeftOutSeries { get; init; }

    private bool DefaultCombinationLine(int series, int seriesCount) =>
        (LineSeriesIndices is { Count: > 0 } lines && lines.Any(index => index < seriesCount) && lines.Count(index => index < seriesCount) < seriesCount
            ? lines.Contains(series)
            : series >= seriesCount - Math.Clamp(LineSeriesCount, 1, Math.Max(seriesCount - 1, 1)));

    public override EmbeddedObjectKind Kind => EmbeddedObjectKind.Chart;

    public override IReadOnlyCollection<ModuleKind> EditableIn =>
    [ModuleKind.Sheets, ModuleKind.Documents, ModuleKind.Presentations];
}

public interface IChartPalette
{
    IReadOnlyList<string> Colours { get; }

    string For(int index);
}

public sealed record ChartColourSet(IReadOnlyList<string> Colours) : IChartPalette
{
    public string For(int index) =>
        Colours.Count == 0 ? "#000000" : Colours[((index % Colours.Count) + Colours.Count) % Colours.Count];
}

public sealed class ChartPalette : IChartPalette
{
    private readonly string[] _colors =
    [
        "#2563EB", "#EA580C", "#16A34A", "#9333EA",
        "#0891B2", "#CA8A04", "#DC2626", "#4B5563",
    ];

    public IReadOnlyList<string> Colours => _colors;

    public string For(int index) => _colors[((index % _colors.Length) + _colors.Length) % _colors.Length];
}

public sealed class AccentChartPalette(IReadOnlyList<uint> accents) : IChartPalette
{
    private readonly IReadOnlyList<uint> _accents = accents.Count > 0 ? accents : throw new ArgumentException("At least one accent is required.", nameof(accents));

    public IReadOnlyList<string> Colours => [.. _accents.Select(Hex)];

    public string For(int index)
    {
        var count = _accents.Count;
        return Hex(_accents[((index % count) + count) % count]);
    }

    private string Hex(uint argb) => $"#{(argb >> 16) & 0xFF:X2}{(argb >> 8) & 0xFF:X2}{argb & 0xFF:X2}";
}
