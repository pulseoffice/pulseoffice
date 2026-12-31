using System.Globalization;
using System.Xml.Linq;
using PulseOffice.Charts;
using PulseOffice.Formats.Odf.TextCodecs;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;

namespace PulseOffice.Formats.Odf;

internal abstract class OdfChartDocumentReader(OdfChartVocabulary vocabulary, IOdfParagraphText paragraphs) : OdfChartXml
{
    protected IOdfParagraphText Paragraphs => paragraphs;

    private readonly OdfChartAxisScales _scales = new();

    private readonly OdfChartSeriesFormats _formats = new();

    private readonly OdfPieSplits _pieSplits = new(PulseChart);
    private readonly OdfStatisticalLayouts _statistical = new(PulseChart);

    public ChartDefinition? Read(XElement chart, string id)
    {
        if (chart.Element(Chart + "plot-area") is not { } plot) return null;

        var title = chart.Element(Chart + "title") is { } titleElement ? paragraphs.Read(titleElement) : null;
        var chartClass = (string?)chart.Attribute(Chart + "class");
        var type = vocabulary.Declared((string?)chart.Attribute(PulseChart + "type"), chartClass,
            vocabulary.Refine(vocabulary.TypeOf(chartClass, Flags(chart, plot)), Traits(chart, plot)));
        var flags = Flags(chart, plot);
        var seriesTypes = plot.Elements(Chart + "series").Select(series => SeriesType(series, chartClass, type, flags)).ToList();
        var numbers = new OdfNumberStyleReader(chart.Document);
        var horizontalStyle = Named(chart, (string?)Axis(plot, "x")?.Attribute(Chart + "style-name"));
        var verticalStyle = Named(chart, (string?)Axis(plot, "y")?.Attribute(Chart + "style-name"));
        var secondaryStyle = Named(chart, (string?)SecondaryAxis(plot)?.Attribute(Chart + "style-name"));
        var formats = plot.Elements(Chart + "series").Select(series => _formats.Read(series, SeriesStyle(chart, series), name => Named(chart, name))).ToList();
        var labelled = plot.Elements(Chart + "series").Select(series => SeriesStyle(chart, series)).FirstOrDefault(style => _formats.LabelsShown(style?.Element(Style + "chart-properties")));
        var classes = plot.Elements(Chart + "series").Select(series => (string?)series.Attribute(Chart + "class") ?? chartClass).ToList();
        var combined = classes.All(vocabulary.Combines) && (type == ChartType.ColumnLine ? seriesTypes.Distinct().Count() > 1 : classes.Distinct(StringComparer.Ordinal).Count() > 1);
        return Source(chart, plot, new ChartDefinition
        {
            Id = id,
            Type = combined ? ChartType.ColumnLine : type == ChartType.ColumnLine ? seriesTypes.FirstOrDefault(ChartType.Column) : type,
            SeriesTypes = combined ? seriesTypes : null,
            SourceSheet = string.Empty,
            SourceRange = string.Empty,
            ChartTitle = string.IsNullOrEmpty(title) ? null : title,
            Legend = vocabulary.LegendOf((string?)chart.Element(Chart + "legend")?.Attribute(Chart + "legend-position")),
            CategoryAxisTitle = AxisTitle(plot, "x"),
            ValueAxisTitle = AxisTitle(plot, "y"),
            ShowGridLines = Axis(plot, "y")?.Elements(Chart + "grid").Any() ?? false,
            ShowDataLabels = plot.Elements(Chart + "series").Any(series => HasLabels(chart, series)),
            SeriesNames = SeriesNames(plot),
            SeriesColors = vocabulary.IsCircular(type) ? null : SeriesColors(chart, plot),
            ThreeDimensional = (string?)PlotProperties(chart, plot)?.Attribute(Chart + "three-dimensional") == "true",
            DataLabels = _formats.ReadLabels(labelled?.Element(Style + "chart-properties"), labelled, numbers),
            CategoryAxis = _scales.Read(horizontalStyle, verticalStyle, numbers),
            ValueAxis = _scales.Read(verticalStyle, horizontalStyle, numbers),
            SecondaryValueAxis = _scales.Read(secondaryStyle, null, numbers),
            SeriesFormats = formats.Any(format => !format.IsPlain) ? [.. formats.Select(format => format.IsPlain ? null : format)] : null,
            PivotSource = PivotOf(chart),
            PieSplit = _pieSplits.Read(chart),
            Statistical = _statistical.Read(chart),
            Style = _statistical.Style(chart),
        });
    }

    private ChartType SeriesType(XElement series, string? chartClass, ChartType chartType, ChartPlotFlags flags)
    {
        var seriesClass = (string?)series.Attribute(Chart + "class") ?? chartClass;
        if (Enum.TryParse<ChartType>((string?)series.Attribute(PulseChart + "series-type"), out var declared) && Enum.IsDefined(declared) && (vocabulary.ClassOf(declared) == seriesClass || declared is ChartType.Scatter or ChartType.ScatterWithLines && seriesClass == "chart:line" && chartClass != "chart:scatter"))
            return declared;
        if (vocabulary.ClassOf(chartType) == seriesClass && chartType != ChartType.ColumnLine) return chartType;
        return vocabulary.TypeOf(seriesClass, seriesClass == "chart:bar" ? flags : default);
    }

    private ChartPivotSource? PivotOf(XElement chart)
    {
        var name = (string?)chart.Attribute(PulseChart + "pivot-source") ?? (string?)chart.Attribute(Loext + "data-pilot-source");
        if (string.IsNullOrWhiteSpace(name)) return null;
        return new ChartPivotSource(name)
        {
            FormatId = int.TryParse((string?)chart.Attribute(PulseChart + "pivot-format"), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var format) && format >= 0 ? format : 0,
            ShowFieldButtons = (string?)chart.Attribute(PulseChart + "pivot-field-buttons") != "false",
        };
    }

    private IReadOnlyList<string?>? SeriesColors(XElement chart, XElement plot)
    {
        var colors = plot.Elements(Chart + "series").Select(series => SeriesColor(chart, series)).ToList();
        return colors.Any(color => color is not null) ? colors : null;
    }

    private string? SeriesColor(XElement chart, XElement series)
    {
        if ((string?)series.Attribute(PulseChart + "automatic-color") == "true") return null;
        var name = (string?)series.Attribute(Chart + "style-name");
        var graphic = Named(chart, name)?.Element(Style + "graphic-properties");
        if (graphic is null) return null;
        var line = (string?)series.Attribute(Chart + "class") == "chart:line" || (string?)chart.Attribute(Chart + "class") is "chart:line" or "chart:scatter";
        var color = line
            ? (string?)graphic.Attribute(Svg + "stroke-color") ?? (string?)graphic.Attribute(Draw + "fill-color")
            : (string?)graphic.Attribute(Draw + "fill") == "none" ? null : (string?)graphic.Attribute(Draw + "fill-color");
        return color is { Length: 7 } && color[0] == '#' ? color.ToUpperInvariant() : null;
    }

    private IReadOnlyList<string>? SeriesNames(XElement plot)
    {
        var names = plot.Elements(Chart + "series").Select(series => (string?)series.Attribute(Loext + "label-string") ?? string.Empty).ToList();
        return names.Any(name => name.Length > 0) ? names : null;
    }

    protected abstract ChartDefinition Source(XElement chart, XElement plot, ChartDefinition common);

    private XElement? Axis(XElement plot, string dimension) =>
        plot.Elements(Chart + "axis").FirstOrDefault(axis => (string?)axis.Attribute(Chart + "dimension") == dimension && !IsSecondary(axis));

    private XElement? SecondaryAxis(XElement plot) =>
        plot.Elements(Chart + "axis").FirstOrDefault(axis => (string?)axis.Attribute(Chart + "dimension") == "y" && IsSecondary(axis));

    private bool IsSecondary(XElement axis) => ((string?)axis.Attribute(Chart + "name"))?.StartsWith("secondary", StringComparison.Ordinal) == true;

    private string? AxisTitle(XElement plot, string dimension) =>
        Axis(plot, dimension)?.Element(Chart + "title") is { } title && paragraphs.Read(title) is { Length: > 0 } text ? text : null;

    private bool HasLabels(XElement chart, XElement series)
    {
        var name = (string?)series.Attribute(Chart + "style-name");
        var properties = Named(chart, name)?.Elements().FirstOrDefault(element => element.Name.LocalName == "chart-properties");
        return _formats.LabelsShown(properties);
    }

    private XElement? PlotProperties(XElement chart, XElement plot)
    {
        var name = (string?)plot.Attribute(Chart + "style-name");
        return Named(chart, name)?.Elements().FirstOrDefault(element => element.Name.LocalName == "chart-properties");
    }

    private OdfChartTraits Traits(XElement chart, XElement plot)
    {
        var properties = PlotProperties(chart, plot);
        var series = plot.Elements(Chart + "series").ToList();
        var styles = series.Select(item => SeriesStyle(chart, item)).ToList();
        return new OdfChartTraits(
            (string?)properties?.Attribute(Chart + "interpolation"),
            (string?)properties?.Attribute(Chart + "japanese-candle-stick") == "true",
            series.Count,
            styles.Any(style => double.TryParse((string?)style?.Elements().FirstOrDefault(element => element.Name.LocalName == "chart-properties")?.Attribute(Chart + "pie-offset"),
                NumberStyles.Float, CultureInfo.InvariantCulture, out var offset) && offset > 0),
            styles.Count > 0 && styles.All(style => (string?)style?.Element(Style + "graphic-properties")?.Attribute(Draw + "stroke") != "none"));
    }

    private XElement? SeriesStyle(XElement chart, XElement series)
    {
        var name = (string?)series.Attribute(Chart + "style-name");
        return Named(chart, name);
    }

    private XElement? Named(XElement chart, string? name)
    {
        if (name is null || chart.Document is not { } document) return null;
        if (document.Annotation<ChartStyleIndex>() is not { } index)
        {
            index = new ChartStyleIndex(document.Descendants(Style + "style"), Style + "name");
            document.AddAnnotation(index);
        }
        return index.Find(name);
    }

    private ChartPlotFlags Flags(XElement chart, XElement plot)
    {
        if (PlotProperties(chart, plot) is not { } properties) return default;

        return new ChartPlotFlags(
            (string?)properties.Attribute(Chart + "vertical") == "true",
            (string?)properties.Attribute(Chart + "stacked") == "true",
            (string?)properties.Attribute(Chart + "percentage") == "true");
    }
}

internal sealed class ChartStyleIndex
{
    private readonly Dictionary<string, XElement> _styles = new(StringComparer.Ordinal);

    public ChartStyleIndex(IEnumerable<XElement> styles, XName nameAttribute)
    {
        foreach (var style in styles)
            if ((string?)style.Attribute(nameAttribute) is { } name) _styles.TryAdd(name, style);
    }

    public XElement? Find(string name) => _styles.GetValueOrDefault(name);
}

internal sealed class CellRangeAddresses
{
    private readonly OdfQualifiedRanges _ranges = new();

    public (string Sheet, string Range) Split(string address)
    {
        var found = _ranges.ReadAll(address);
        if (found.Count == 0) return (string.Empty, "A1");

        var range = Enclosing(found.Where(item => item.Sheet == found[0].Sheet).Select(item => item.Range));
        return (found[0].Sheet, range.IsSingleCell ? range.Start.ToA1() : $"{range.Start.ToA1()}:{range.End.ToA1()}");
    }

    public string Union(IEnumerable<string> addresses)
    {
        var found = addresses.SelectMany(_ranges.ReadAll).ToList();
        if (found.Count == 0) return string.Empty;

        return _ranges.Write(found[0].Sheet, Enclosing(found.Where(item => item.Sheet == found[0].Sheet).Select(item => item.Range)));
    }

    private CellRange Enclosing(IEnumerable<CellRange> ranges)
    {
        var list = ranges.ToList();
        return new CellRange(
            new CellAddress(list.Min(range => range.Start.Row), list.Min(range => range.Start.Column)),
            new CellAddress(list.Max(range => range.End.Row), list.Max(range => range.End.Column)));
    }
}

internal sealed class SheetChartDocumentReader(OdfChartVocabulary vocabulary, CellRangeAddresses addresses, IOdfParagraphText paragraphs)
    : OdfChartDocumentReader(vocabulary, paragraphs)
{
    protected override ChartDefinition Source(XElement chart, XElement plot, ChartDefinition common)
    {
        var whole = (string?)plot.Attribute(Table + "cell-range-address") ?? addresses.Union(
            plot.Descendants().SelectMany(e => e.Attributes())
                .Where(a => a.Name.LocalName is "values-cell-range-address" or "label-cell-address" or "cell-range-address")
                .Select(a => a.Value));
        var declared = (string?)plot.Attribute(Chart + "data-source-has-labels");
        var (sheet, range) = addresses.Split(whole);
        var firstSeries = addresses.Split((string?)plot.Elements(Chart + "series").FirstOrDefault()?.Attribute(Chart + "values-cell-range-address") ?? string.Empty);
        var inRows = CellRange.TryParseA1(firstSeries.Range, out var values) && values.RowCount == 1 && values.ColumnCount > 1;

        return _layout.Settle(common with
        {
            SourceSheet = sheet,
            SourceRange = range,
            FirstRowIsHeader = declared is null ? inRows ? Categorised(plot) : Named(plot) : declared is "both" or "row",
            FirstColumnIsCategory = declared is null ? inRows ? Named(plot) : Categorised(plot) : declared is "both" or "column",
            SeriesInColumns = !inRows,
            ChartTitle = common.ChartTitle,
        }, Sources(plot, common.Type));
    }

    private readonly SeriesSourceAddresses _sources = new();
    private readonly ChartSourceLayout _layout = new();

    private IReadOnlyList<ChartSeriesSource> Sources(XElement plot, ChartType type)
    {
        var categories = _sources.Model((string?)plot.Elements(Chart + "axis").Elements(Chart + "categories").FirstOrDefault()?.Attribute(Table + "cell-range-address"));
        var sources = new List<ChartSeriesSource>();
        foreach (var series in plot.Elements(Chart + "series"))
        {
            var domains = series.Elements(Chart + "domain").Select(domain => _sources.Model((string?)domain.Attribute(Table + "cell-range-address"))).ToList();
            var label = _sources.Model((string?)series.Attribute(Chart + "label-cell-address"));
            var values = _sources.Model((string?)series.Attribute(Chart + "values-cell-range-address"));
            if (type is ChartType.Bubble && domains.Count > 0)
            {
                var across = domains.Count > 1 ? domains[1] : categories;
                sources.Add(new ChartSeriesSource(label, domains[0], across));
                sources.Add(new ChartSeriesSource(null, values, across));
            }
            else sources.Add(new ChartSeriesSource(label, values, domains.Count > 0 ? domains[^1] : _sources.Model((string?)series.Attribute(PulseChart + "across-range")) ?? categories));
        }
        return sources.Any(source => source.Values is not null) ? sources : [];
    }

    private bool Named(XElement plot) => plot.Elements(Chart + "series").Any(series => series.Attribute(Chart + "label-cell-address") is not null || series.Attribute(Loext + "label-string") is not null);

    private bool Categorised(XElement plot) => plot.Descendants(Chart + "categories").Any();
}
