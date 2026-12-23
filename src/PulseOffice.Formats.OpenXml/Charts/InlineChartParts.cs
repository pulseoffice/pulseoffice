using DocumentFormat.OpenXml.Packaging;
using PulseOffice.Charts;

namespace PulseOffice.Formats.OpenXml;

public sealed class InlineChartParts
{
    private readonly ChartSpaceBuilder _builder;
    private readonly ChartSpaceReader _reader;
    private readonly LiteralSeriesSource _literals = new();
    private readonly ChartInlineErrorValues _errors = new();
    private readonly ChartStyleParts _styleParts = new();
    private readonly ChartDataWorkbook _workbook;

    public InlineChartParts()
        : this(false)
    {
    }

    public InlineChartParts(bool themedSeries)
        : this(themedSeries, new OpenXmlCharacterGuard(new PulseOffice.Foundation.Text.XmlTextCharacters()))
    {
    }

    public InlineChartParts(bool themedSeries, IOpenXmlCharacterGuard characters)
    {
        ArgumentNullException.ThrowIfNull(characters);
        _workbook = new ChartDataWorkbook(characters);
        var families = new ChartFamilies();
        _builder = new ChartSpaceBuilder(families, themedSeries);
        _reader = new ChartSpaceReader(families, new PulseOffice.Formats.OpenXml.DrawingML.DrawingPlainText(), themedSeries);
    }

    public string Write(OpenXmlPart owner, ChartDefinition chart)
    {
        var chartPart = owner.AddNewPart<ChartPart>();
        var data = chart.InlineData ?? ChartData.Empty;
        var referenced = _workbook.Accepts(chart, data);
        chartPart.ChartSpace = _builder.Build(chart, data, referenced ? new WorkbookSeriesSource(data, chart) : _literals);
        if (referenced) _workbook.Attach(chartPart, data);
        chartPart.ChartSpace.Save();
        _styleParts.Write(chartPart, chart.Style);
        return owner.GetIdOfPart(chartPart);
    }

    public ChartDefinition? Read(OpenXmlPart owner, string? relationshipId, string id)
    {
        if (relationshipId is null || !owner.TryGetPartById(relationshipId, out var part) || part is not ChartPart { ChartSpace: { } space }) return null;
        if (_reader.Read(space) is not { } content) return null;
        var read = _errors.Refresh(content.Decorate(new ChartDefinition
        {
            Id = id,
            Type = content.Type,
            SourceSheet = string.Empty,
            SourceRange = string.Empty,
            InlineData = _reader.Literals(content.Series),
        }));
        return read with { Style = _styleParts.Read((ChartPart)part, read.Style) };
    }
}
