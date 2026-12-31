using System.Globalization;
using System.Xml.Linq;
using PulseOffice.Charts;
using PulseOffice.Formats.Odf.TextCodecs;
using PulseOffice.Foundation.Units;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;

namespace PulseOffice.Formats.Odf;

internal abstract class OdfChartXml
{
    protected static readonly XNamespace Office = OdfPackage.Namespaces.Office;
    protected static readonly XNamespace Chart = OdfPackage.Namespaces.Chart;
    protected static readonly XNamespace Style = OdfPackage.Namespaces.Style;
    protected static readonly XNamespace Table = OdfPackage.Namespaces.Table;
    protected static readonly XNamespace Text = OdfPackage.Namespaces.Text;
    protected static readonly XNamespace Svg = OdfPackage.Namespaces.Svg;
    protected static readonly XNamespace Xlink = OdfPackage.Namespaces.Xlink;
    protected static readonly XNamespace Draw = OdfPackage.Namespaces.Draw;
    protected static readonly XNamespace Loext = OdfPackage.Namespaces.Loext;
    protected static readonly XNamespace PulseChart = "urn:pulseoffice:chart";

    protected const string PlotStyleName = "pulseoffice-plot";

    protected const string SeriesStylePrefix = "pulseoffice-series-";

    protected const string AxisStyleName = "pulseoffice-axis";

    protected const string ValueAxisStyleName = "pulseoffice-axis-y";

    protected const string SecondaryAxisStyleName = "pulseoffice-axis-y2";

    protected const string SecondaryAxisName = "secondary-y";

    protected const string ChartStyleName = "pulseoffice-chart";

    protected const string WallStyleName = "pulseoffice-wall";

    protected const string LegendStyleName = "pulseoffice-legend";

    protected const string TitleStyleName = "pulseoffice-title";

    protected const string GridStyleName = "pulseoffice-grid";

    protected const string Hairline = "#b3b3b3";

    protected const string DefaultLineWidth = "2.25pt";
}

internal abstract class OdfChartDocumentBuilder(OdfChartVocabulary vocabulary, OdfUnits units, IOdfParagraphText paragraphs) : OdfChartXml
{
    private readonly ChartPalette _palette = new();

    protected IOdfParagraphText Paragraphs => paragraphs;

    private readonly OdfChartAxisScales _scales = new();

    private readonly OdfChartSeriesFormats _formats = new();

    public XDocument Build(ChartDefinition definition, ChartData data, DocumentSize frame) =>
        Build(definition, data, frame, CultureInfo.InvariantCulture);

    public XDocument Build(ChartDefinition definition, ChartData data, DocumentSize frame, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        definition = Prepared(definition, data);
        var size = frame.IsEmpty ? definition.NaturalSize : frame;
        var types = CombinedTypes(definition, data);
        var chartClass = types.Count > 0 ? vocabulary.ClassOf(types) : vocabulary.ClassOf(definition.Type);
        var plot = new XElement(Chart + "plot-area", new XAttribute(Chart + "style-name", PlotStyleName), PlotAttributes(definition));

        var extraStyles = new List<XElement>();
        var circular = vocabulary.IsCircular(definition.Type);
        var secondary = definition.HasSecondaryAxis && !circular;
        var categories = CategoriesAddress(definition, data);
        var horizontal = Axis("x", "primary-x", AxisStyleName, definition.CategoryAxisTitle, false);
        if (categories is not null)
            horizontal.Add(new XElement(Chart + "categories", new XAttribute(Table + "cell-range-address", categories)));

        if (!circular)
        {
            plot.Add(horizontal, Axis("y", "primary-y", ValueAxisStyleName, definition.ValueAxisTitle, definition.ShowGridLines));
            if (secondary) plot.Add(Axis("y", SecondaryAxisName, SecondaryAxisStyleName, null, false));
        }
        else if (categories is not null)
            plot.Add(horizontal);

        var lanes = _lanes.Of(definition.Type, data);
        foreach (var (index, values, domains) in Plotted(definition, data, lanes))
            plot.Add(new XElement(Chart + "series",
                new XAttribute(Chart + "style-name", SeriesStyleName(index)),
                secondary && definition.SeriesFormat(index).SecondaryAxis ? new XAttribute(Chart + "attached-axis", SecondaryAxisName) : null,
                values is { Length: > 0 } ? new XAttribute(Chart + "values-cell-range-address", values) : null,
                definition.ExplicitSeriesColor(index) is null ? new XAttribute(PulseChart + "automatic-color", "true") : null,
                definition.ExplicitSeriesName(index) is { } explicitName
                    ? new XAttribute(Loext + "label-string", explicitName)
                    : LabelAddress(definition, data, index) is { Length: > 0 } label ? new XAttribute(Chart + "label-cell-address", label) : null,
                new XAttribute(Chart + "class", definition.Type == ChartType.ColumnLine && lanes is null ? definition.IsScatterSeries(index, data.Series.Count) ? "chart:line" : vocabulary.ClassOf(definition.SeriesType(index, data.Series.Count)) : chartClass),
                definition.Type == ChartType.ColumnLine && lanes is null ? new XAttribute(PulseChart + "series-type", definition.SeriesType(index, data.Series.Count).ToString()) : null,
                definition.IsScatterSeries(index, data.Series.Count) ? Across(definition, data, index) : null,
                SourceFormat(data, index),
                domains.Select(domain => new XElement(Chart + "domain", new XAttribute(Table + "cell-range-address", domain))),
                _formats.Children(SeriesStyleName(index), definition.SeriesFormat(index, data), extraStyles,
                    definition.SeriesColor(index, (IChartPalette?)data.Palette ?? _palette))));

        if (!vocabulary.IsCircular(definition.Type)) plot.Add(new XElement(Chart + "wall", new XAttribute(Chart + "style-name", WallStyleName)));

        var chart = new XElement(Chart + "chart",
            new XAttribute(Chart + "style-name", ChartStyleName),
            new XAttribute(Chart + "class", chartClass),
            new XAttribute(PulseChart + "type", definition.Type.ToString()),
            new XAttribute(Svg + "width", units.Cm(size.Width)),
            new XAttribute(Svg + "height", units.Cm(size.Height)),
            PivotAttributes(definition.PivotSource),
            _pieSplits.Attributes(definition),
            _statistical.Attributes(definition));

        if (definition.ChartTitle is { Length: > 0 } title)
            chart.Add(new XElement(Chart + "title", new XAttribute(Chart + "style-name", TitleStyleName), paragraphs.Paragraphs(title)));
        if (definition.Legend != LegendPosition.None)
            chart.Add(new XElement(Chart + "legend",
                new XAttribute(Chart + "legend-position", vocabulary.LegendName(definition.Legend)),
                new XAttribute(Chart + "style-name", LegendStyleName)));

        chart.Add(plot);
        chart.Add(Supplement(data, culture));

        return new XDocument(new XElement(Office + "document-content",
            new XAttribute(XNamespace.Xmlns + "office", Office.NamespaceName),
            new XAttribute(XNamespace.Xmlns + "chart", Chart.NamespaceName),
            new XAttribute(XNamespace.Xmlns + "style", Style.NamespaceName),
            new XAttribute(XNamespace.Xmlns + "table", Table.NamespaceName),
            new XAttribute(XNamespace.Xmlns + "text", Text.NamespaceName),
            new XAttribute(XNamespace.Xmlns + "svg", Svg.NamespaceName),
            new XAttribute(XNamespace.Xmlns + "draw", Draw.NamespaceName),
            new XAttribute(XNamespace.Xmlns + "xlink", Xlink.NamespaceName),
            new XAttribute(XNamespace.Xmlns + "loext", Loext.NamespaceName),
            new XAttribute(XNamespace.Xmlns + "number", OdfPackage.Namespaces.Number.NamespaceName),
            new XAttribute(XNamespace.Xmlns + "pulseoffice", PulseChart.NamespaceName),
            new XAttribute(Office + "version", "1.3"),
            new XElement(Office + "automatic-styles", PlotStyle(definition, types), AxisStyles(definition, secondary, extraStyles), FrameStyles(),
                Enumerable.Range(0, data.Series.Count).Select(index => SeriesStyle(index, data.Series.Count, definition, circular ? null : definition.SeriesColor(index, (IChartPalette?)data.Palette ?? _palette), extraStyles)).ToList(), extraStyles),
            new XElement(Office + "body", new XElement(Office + "chart", chart))));
    }

    private IReadOnlyList<ChartType> CombinedTypes(ChartDefinition definition, ChartData data) =>
        definition.Type == ChartType.ColumnLine ? [.. Enumerable.Range(0, data.Series.Count).Select(index => definition.SeriesType(index, data.Series.Count))] : [];

    private readonly OdfPieSplits _pieSplits = new(PulseChart);
    private readonly OdfStatisticalLayouts _statistical = new(PulseChart);
    private readonly XyChartLanes _lanes = new();

    private IEnumerable<(int Index, string? Values, IReadOnlyList<string> Domains)> Plotted(ChartDefinition definition, ChartData data, XyLanes? lanes)
    {
        if (lanes is null)
        {
            for (var index = 0; index < data.Series.Count; index++)
                yield return (index, ValuesAddress(definition, data, index), []);
            yield break;
        }

        var x = lanes.XSeries is { } column ? ValuesAddress(definition, data, column) : XAddress(definition, data);
        foreach (var plotted in lanes.Plotted)
        {
            var y = ValuesAddress(definition, data, plotted.Series);
            if (definition.Type is ChartType.Bubble)
                yield return (plotted.Series, plotted.Size is { } size ? ValuesAddress(definition, data, size) : y, [.. new[] { y, x }.OfType<string>()]);
            else
                yield return (plotted.Series, y, x is null ? [] : [x]);
        }
    }

    protected virtual XAttribute? Across(ChartDefinition definition, ChartData data, int index) => null;

    protected virtual XAttribute? SourceFormat(ChartData data, int index) => null;

    protected virtual string? XAddress(ChartDefinition definition, ChartData data) => CategoriesAddress(definition, data);

    protected abstract IEnumerable<XAttribute> PlotAttributes(ChartDefinition definition);

    private IEnumerable<XAttribute> PivotAttributes(ChartPivotSource? pivot) =>
        pivot is null
            ? []
            :
            [
                new(Loext + "data-pilot-source", pivot.PivotName),
                new(PulseChart + "pivot-source", pivot.PivotName),
                new(PulseChart + "pivot-format", pivot.FormatId.ToString(CultureInfo.InvariantCulture)),
                new(PulseChart + "pivot-field-buttons", pivot.ShowFieldButtons ? "true" : "false"),
            ];

    protected abstract string? ValuesAddress(ChartDefinition definition, ChartData data, int series);

    protected abstract string? LabelAddress(ChartDefinition definition, ChartData data, int series);

    protected virtual ChartDefinition Prepared(ChartDefinition definition, ChartData data) => definition;

    protected virtual IEnumerable<XElement> Supplement(ChartData data, CultureInfo culture) => [];

    protected virtual string? CategoriesAddress(ChartDefinition definition, ChartData data) => null;

    private XElement Axis(string dimension, string name, string style, string? title, bool grid)
    {
        var axis = new XElement(Chart + "axis", new XAttribute(Chart + "dimension", dimension), new XAttribute(Chart + "name", name),
            new XAttribute(Chart + "style-name", style));
        if (title is { Length: > 0 }) axis.Add(new XElement(Chart + "title", paragraphs.Paragraphs(title)));
        if (grid) axis.Add(new XElement(Chart + "grid", new XAttribute(Chart + "style-name", GridStyleName), new XAttribute(Chart + "class", "major")));
        return axis;
    }

    private IEnumerable<XElement> AxisStyles(ChartDefinition definition, bool secondary, IList<XElement> numberStyles)
    {
        yield return _scales.AxisStyle(AxisStyleName, definition.CategoryAxis, definition.ValueAxis, numberStyles);
        yield return _scales.AxisStyle(ValueAxisStyleName, definition.ValueAxis, definition.CategoryAxis, numberStyles);
        if (secondary) yield return _scales.AxisStyle(SecondaryAxisStyleName, definition.SecondaryValueAxis, ChartAxisScale.Automatic with { Crossing = AxisCrossing.Maximum }, numberStyles);
    }

    private XElement TextSize() =>
        new(Style + "text-properties", new XAttribute(OdfPackage.Namespaces.Fo + "font-size", "10pt"));

    private IEnumerable<XElement> FrameStyles()
    {
        yield return Graphic(ChartStyleName, new XAttribute(Draw + "stroke", "none"), new XAttribute(Draw + "fill", "none"));
        yield return Graphic(WallStyleName, new XAttribute(Draw + "stroke", "solid"), new XAttribute(Svg + "stroke-color", Hairline), new XAttribute(Draw + "fill", "none"));
        yield return Graphic(GridStyleName, new XAttribute(Svg + "stroke-color", Hairline));
        yield return new XElement(Style + "style",
            new XAttribute(Style + "name", TitleStyleName),
            new XAttribute(Style + "family", "chart"),
            new XElement(Style + "text-properties",
                new XAttribute(OdfPackage.Namespaces.Fo + "font-size", "13pt"),
                new XAttribute(OdfPackage.Namespaces.Fo + "font-weight", "bold")));
        var legend = Graphic(LegendStyleName, new XAttribute(Draw + "stroke", "none"), new XAttribute(Draw + "fill", "none"));
        legend.Add(TextSize());
        yield return legend;
    }

    private XElement Graphic(string name, params XAttribute[] attributes) =>
        new(Style + "style",
            new XAttribute(Style + "name", name),
            new XAttribute(Style + "family", "chart"),
            new XElement(Style + "graphic-properties", attributes));

    private string SeriesStyleName(int index) => $"{SeriesStylePrefix}{index + 1}";

    private XElement SeriesStyle(int index, int count, ChartDefinition definition, string? colour, IList<XElement> numberStyles)
    {
        var format = definition.SeriesFormat(index);
        var properties = new XElement(Style + "chart-properties", _formats.LabelProperties(definition.ShowDataLabels, definition.DataLabels), _formats.MarkerProperties(format),
            _formats.LabelSeparator(definition.ShowDataLabels, definition.DataLabels));
        if (vocabulary.PieOffsetOf(definition.SeriesType(index, count)) is > 0 and var offset)
            properties.Add(new XAttribute(Chart + "pie-offset", offset.ToString(CultureInfo.InvariantCulture)));

        var lined = definition.IsPlottedLine(index, count) || vocabulary.ClassOf(definition.Type) == "chart:line";
        if ((lined || vocabulary.ScatterLinesOf(definition.Type) is not null) && properties.Attribute(Chart + "symbol-type") is null)
            properties.Add(new XAttribute(Chart + "symbol-type", "automatic"));

        var graphic = new XElement(Style + "graphic-properties");
        if (colour is not null)
            graphic.Add(new XAttribute(Draw + "fill", "solid"),
                new XAttribute(Draw + "fill-color", colour.ToLowerInvariant()),
                new XAttribute(Svg + "stroke-color", colour.ToLowerInvariant()));
        if (vocabulary.ScatterLinesOf(definition.IsScatterSeries(index, count) ? definition.SeriesType(index, count) : definition.Type) is false)
            graphic.Add(new XAttribute(Draw + "stroke", "none"));
        graphic.Add(_formats.LineProperties(format, vocabulary.DrawsLine(definition.SeriesType(index, count))));
        if (lined && graphic.Attribute(Svg + "stroke-width") is null)
            graphic.Add(new XAttribute(Svg + "stroke-width", DefaultLineWidth));

        return new XElement(Style + "style",
            new XAttribute(Style + "name", SeriesStyleName(index)),
            new XAttribute(Style + "family", "chart"),
            _formats.LabelNumberStyle(SeriesStyleName(index), definition.ShowDataLabels, definition.DataLabels, numberStyles) is { } dataStyle ? new XAttribute(Style + "data-style-name", dataStyle) : null,
            properties,
            graphic.HasAttributes ? graphic : null);
    }

    private XElement PlotStyle(ChartDefinition definition, IReadOnlyList<ChartType> types)
    {
        var flags = types.Count > 0 ? vocabulary.FlagsOf(types) : vocabulary.FlagsOf(definition.Type);
        var properties = new XElement(Style + "chart-properties");
        if (flags.Horizontal) properties.Add(new XAttribute(Chart + "vertical", "true"));
        if (flags.Stacked) properties.Add(new XAttribute(Chart + "stacked", "true"));
        if (flags.Percent) properties.Add(new XAttribute(Chart + "percentage", "true"));
        if (definition.ThreeDimensional) properties.Add(new XAttribute(Chart + "three-dimensional", "true"));
        if (vocabulary.InterpolationOf(definition.Type) is { } interpolation) properties.Add(new XAttribute(Chart + "interpolation", interpolation));
        if (vocabulary.IsCandlestick(definition.Type) || types.Any(vocabulary.IsCandlestick)) properties.Add(new XAttribute(Chart + "japanese-candle-stick", "true"));

        return new XElement(Style + "style",
            new XAttribute(Style + "name", PlotStyleName),
            new XAttribute(Style + "family", "chart"),
            properties);
    }
}

internal sealed class SheetChartDocumentBuilder(OdfChartVocabulary vocabulary, OdfUnits units, IOdfParagraphText paragraphs)
    : OdfChartDocumentBuilder(vocabulary, units, paragraphs)
{
    private readonly SeriesSourceAddresses _sources = new();

    protected override IEnumerable<XAttribute> PlotAttributes(ChartDefinition definition) =>
        definition.HasSeriesSources
            ?
            [
                new(Table + "cell-range-address", _sources.Whole(definition)),
                new(Chart + "data-source-has-labels", "none"),
            ]
            : Compact(definition);

    private IEnumerable<XAttribute> Compact(ChartDefinition definition) =>
    [
        new(Table + "cell-range-address", new SourceRange(definition).Whole()),
        new(Chart + "data-source-has-labels", (_fit.Fit(definition).FirstRowIsHeader, _fit.Fit(definition).FirstColumnIsCategory) switch
        {
            (true, true) => "both",
            (true, false) => "row",
            (false, true) => "column",
            _ => "none",
        }),
    ];

    protected override string? ValuesAddress(ChartDefinition definition, ChartData data, int series) =>
        definition.HasSeriesSources ? _sources.Values(definition, series) : new SourceRange(definition).Values(series);

    protected override string? LabelAddress(ChartDefinition definition, ChartData data, int series) =>
        definition.HasSeriesSources ? _sources.Label(definition, series) : new SourceRange(definition).Label(series);

    protected override string? CategoriesAddress(ChartDefinition definition, ChartData data) =>
        definition.HasSeriesSources ? _sources.Categories(definition) : _fit.Fit(definition) is var fitted && (fitted.SeriesInColumns ? fitted.FirstColumnIsCategory : fitted.FirstRowIsHeader) ? new SourceRange(fitted).Categories() : null;

    protected override XAttribute? Across(ChartDefinition definition, ChartData data, int index) =>
        definition.HasSeriesSources && _sources.Categories(definition, index) is { } address ? new XAttribute(PulseChart + "across-range", address) : null;

    private readonly ChartLabelFit _fit = new();

    private sealed class SourceRange(ChartDefinition source)
    {
        private readonly ChartDefinition definition = new ChartLabelFit().Fit(source);

        private readonly CellRange _range = CellRange.TryParseA1(source.SourceRange, out var parsed)
            ? parsed
            : CellRange.Single(new CellAddress(0, 0));

        private int DataTop => definition.FirstRowIsHeader ? _range.Start.Row + 1 : _range.Start.Row;

        private int DataLeft => definition.FirstColumnIsCategory ? _range.Start.Column + 1 : _range.Start.Column;

        public string Whole() => Range(_range.Start, _range.End);

        public string Values(int index) =>
            definition.SeriesInColumns
                ? Range(new CellAddress(DataTop, DataLeft + index), new CellAddress(_range.End.Row, DataLeft + index))
                : Range(new CellAddress(DataTop + index, DataLeft), new CellAddress(DataTop + index, _range.End.Column));

        public string Label(int index) =>
            Cell(definition.SeriesInColumns
                ? new CellAddress(_range.Start.Row, DataLeft + index)
                : new CellAddress(DataTop + index, _range.Start.Column));

        private readonly PulseOffice.Sheets.Engine.Parsing.SheetNameQuoting _quoting = new();

        public string? Categories() =>
            definition.SeriesInColumns
                ? (DataTop <= _range.End.Row ? Range(new CellAddress(DataTop, _range.Start.Column), new CellAddress(_range.End.Row, _range.Start.Column)) : null)
                : (DataLeft <= _range.End.Column ? Range(new CellAddress(_range.Start.Row, DataLeft), new CellAddress(_range.Start.Row, _range.End.Column)) : null);

        private string Cell(CellAddress address) =>
            string.IsNullOrEmpty(definition.SourceSheet) ? "." + address.ToA1() : _quoting.QualifiedInFile(definition.SourceSheet, address.ToA1());

        private string Range(CellAddress from, CellAddress to) => $"{Cell(from)}:{Cell(to)}";
    }
}

internal sealed class InlineChartDocumentBuilder(OdfChartVocabulary vocabulary, OdfUnits units, IOdfParagraphText paragraphs)
    : OdfChartDocumentBuilder(vocabulary, units, paragraphs)
{
    protected override IEnumerable<XAttribute> PlotAttributes(ChartDefinition definition) => [];

    private readonly ChartInlineErrorValues _errors = new();

    protected override XAttribute? Across(ChartDefinition definition, ChartData data, int index) =>
        data.Series[index].Across is { } across
            ? new XAttribute(PulseChart + "across-values", string.Join(' ', across.Select(value => value.ToString("R", CultureInfo.InvariantCulture))))
            : null;

    protected override XAttribute? SourceFormat(ChartData data, int index) =>
        data.Series[index].FormatCode is { Length: > 0 } code ? new XAttribute(PulseChart + "source-format", code) : null;

    protected override ChartDefinition Prepared(ChartDefinition definition, ChartData data)
    {
        var shift = Levels(data).Count;
        if (shift == 0) return definition;
        var columns = Enumerable.Range(1, Math.Max(data.Series.Count, (data.HiddenColumns ?? []).Select(column => column.Column).DefaultIfEmpty(0).Max()))
            .ToDictionary(column => column, column => column + shift);
        return _errors.Remap(definition, columns);
    }

    protected override string? CategoriesAddress(ChartDefinition definition, ChartData data)
    {
        var levels = Levels(data);
        return levels.Count == 0 ? null : $"local-table.A2:.{Letters(levels.Count)}{Rows(data) + 1}";
    }

    protected override string XAddress(ChartDefinition definition, ChartData data)
    {
        var column = Letters(Levels(data).Count);
        return $"local-table.{column}2:.{column}{Rows(data) + 1}";
    }

    protected override string ValuesAddress(ChartDefinition definition, ChartData data, int series)
    {
        var column = Letters(Levels(data).Count + series + 1);
        return $"local-table.{column}2:.{column}{Rows(data) + 1}";
    }

    protected override string LabelAddress(ChartDefinition definition, ChartData data, int series) =>
        $"local-table.{Letters(Levels(data).Count + series + 1)}1";

    private const int MostColumns = 1024;

    protected override IEnumerable<XElement> Supplement(ChartData data, CultureInfo culture)
    {
        var levels = Levels(data);
        var shift = levels.Count;
        var hidden = (data.HiddenColumns ?? [])
            .Where(column => column.Column > data.Series.Count && column.Column + shift < MostColumns)
            .GroupBy(column => column.Column + shift)
            .ToDictionary(group => group.Key, group => group.First());
        var width = Math.Max(shift + data.Series.Count, hidden.Keys.DefaultIfEmpty(0).Max()) + 1;

        var table = new XElement(Table + "table", new XAttribute(Table + "name", "local-table"),
            new XElement(Table + "table-header-columns", new XElement(Table + "table-column", shift > 0 ? new XAttribute(Table + "number-columns-repeated", shift + 1) : null)),
            new XElement(Table + "table-columns", new XElement(Table + "table-column", new XAttribute(Table + "number-columns-repeated", Math.Max(1, width - shift - 1)))),
            new XElement(Table + "table-header-rows",
                new XElement(Table + "table-row", Enumerable.Range(0, width).Select(column =>
                    TextCell(column > shift && column <= shift + data.Series.Count ? data.Series[column - shift - 1].Name : string.Empty)))));

        var rows = new XElement(Table + "table-rows");
        for (var row = 0; row < Rows(data); row++)
            rows.Add(new XElement(Table + "table-row", Enumerable.Range(0, width).Select(column => Cell(data, hidden, levels, row, column, culture))));
        table.Add(rows);

        yield return table;
    }

    private IReadOnlyList<IReadOnlyList<string>> Levels(ChartData data) =>
        data.CategoryLevels is { } levels && levels.Count < MostColumns / 2 ? levels : [];

    private string Letters(int column) => new CellAddress(0, column).ToA1().TrimEnd('1');

    private XElement Cell(ChartData data, IReadOnlyDictionary<int, ChartHiddenColumn> hidden, IReadOnlyList<IReadOnlyList<string>> levels, int row, int column, CultureInfo culture)
    {
        var shift = levels.Count;
        if (column < shift) return TextCell(row < levels[column].Count ? levels[column][row] : string.Empty);
        if (column == shift && data.XValues is { } across && row < across.Count && double.IsFinite(across[row]))
            return new XElement(Table + "table-cell",
                new XAttribute(Office + "value-type", "float"),
                new XAttribute(Office + "value", across[row].ToString(CultureInfo.InvariantCulture)),
                Paragraphs.Paragraphs(row < data.Categories.Count ? data.Categories[row] : across[row].ToString(culture)));
        if (column == shift) return TextCell(row < data.Categories.Count ? data.Categories[row] : string.Empty);
        if (column <= shift + data.Series.Count)
        {
            var values = data.Series[column - shift - 1].Values;
            return NumberCell(row < values.Count ? values[row] : double.NaN, culture);
        }
        if (hidden.TryGetValue(column, out var extra)) return NumberCell(row < extra.Values.Count ? extra.Values[row] : double.NaN, culture);
        return new XElement(Table + "table-cell");
    }

    private int Rows(ChartData data) => data.Series.Select(series => series.Values.Count).Append(data.Categories.Count).Max();

    private XElement NumberCell(double value, CultureInfo culture) => !double.IsFinite(value)
        ? new(Table + "table-cell")
        : new(Table + "table-cell",
            new XAttribute(Office + "value-type", "float"),
            new XAttribute(Office + "value", value.ToString(CultureInfo.InvariantCulture)),
            new XElement(Text + "p", value.ToString(culture)));

    private XElement TextCell(string text) =>
        new(Table + "table-cell", new XAttribute(Office + "value-type", "string"), Paragraphs.Paragraphs(text));
}
