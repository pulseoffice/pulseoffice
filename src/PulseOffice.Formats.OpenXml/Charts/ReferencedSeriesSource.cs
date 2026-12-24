using System.Globalization;
using DocumentFormat.OpenXml;
using PulseOffice.Charts;
using PulseOffice.Sheets.Engine.Operations;
using C = DocumentFormat.OpenXml.Drawing.Charts;

namespace PulseOffice.Formats.OpenXml;

internal sealed class ReferencedSeriesSource(ChartDefinition definition, IChartSourceReferences references) : ISeriesSource
{
    private readonly LiteralSeriesSource _literals = new();
    private readonly OoxmlRangeFormulas _formulas = new(references);
    private readonly IReadOnlyList<ChartSeriesSource> _sources = definition.SeriesSources ?? [];

    public OpenXmlElement Name(int index, string name) =>
        definition.ExplicitSeriesName(index) is null && Formula(Source(index)?.Name) is { } formula
            ? new C.SeriesText(new C.StringReference
            {
                Formula = new C.Formula(formula),
                StringCache = new C.StringCache(new C.PointCount { Val = 1u }, new C.StringPoint(new C.NumericValue(name)) { Index = 0u }),
            })
            : _literals.Name(index, name);

    private readonly OoxmlCategoryLevels _levels = new();

    public OpenXmlElement Categories(ChartData data) =>
        Formula(definition.CategoryReference) is { } formula
            ? _levels.Referenced(formula, data)
            : _literals.Categories(data);

    public OpenXmlElement Values(int index, ChartSeries series) =>
        Formula(Source(index)?.Values) is { } formula ? new C.Values(Numbers(formula, series.Values, series.FormatCode)) : _literals.Values(index, series);

    public OpenXmlElement Across(int index, IReadOnlyList<double> values) =>
        Formula(Source(index)?.Categories) is { } formula ? new C.XValues(Numbers(formula, values, null)) : _literals.Across(index, values);

    private C.NumberReference Numbers(string formula, IReadOnlyList<double> values, string? format)
    {
        var cache = new C.NumberingCache(new C.FormatCode(format ?? "General"), new C.PointCount { Val = (uint)values.Count });
        for (var i = 0; i < values.Count; i++)
            if (double.IsFinite(values[i]))
                cache.AppendChild(new C.NumericPoint(new C.NumericValue(values[i].ToString(CultureInfo.InvariantCulture))) { Index = (uint)i });
        return new C.NumberReference { Formula = new C.Formula(formula), NumberingCache = cache };
    }

    private ChartSeriesSource? Source(int index) => index >= 0 && index < _sources.Count ? _sources[index] : null;

    private string? Formula(string? text) => _formulas.Formula(text);
}
