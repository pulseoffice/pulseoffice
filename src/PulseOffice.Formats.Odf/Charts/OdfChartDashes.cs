using System.Xml.Linq;
using PulseOffice.Charts;
using PulseOffice.Drawing.Shapes;

namespace PulseOffice.Formats.Odf;

internal sealed class OdfChartDashes : OdfChartXml
{
    public const string StylesPath = "styles.xml";

    private const string StrokeDash = "stroke-dash";

    private readonly OdfDashPatterns _patterns = new();

    private readonly OdfMeasure _measure = new();

    private readonly (LineDash Dash, string Name, ShapeDashPattern Pattern)[] _known =
    [
        (LineDash.Dash, "Dash", Relative(4, 0, 2)),
        (LineDash.Dot, "Dot", Relative(1, 0, 1.5)),
        (LineDash.DashDot, "DashDot", Relative(4, 1, 2)),
    ];

    public IEnumerable<XAttribute> Attributes(LineDash dash)
    {
        if (dash == LineDash.Solid) yield break;
        yield return new XAttribute(Draw + "stroke", "dash");
        yield return new XAttribute(Draw + StrokeDash, _known.First(entry => entry.Dash == dash).Name);
    }

    public XDocument? Styles(XDocument content)
    {
        ArgumentNullException.ThrowIfNull(content);
        var used = content.Descendants(Style + "graphic-properties").Select(graphic => (string?)graphic.Attribute(Draw + StrokeDash)).OfType<string>().ToHashSet(StringComparer.Ordinal);
        var definitions = _known.Where(entry => used.Contains(entry.Name))
            .Select(entry => new XElement(Draw + StrokeDash, new XAttribute(Draw + "name", entry.Name), _patterns.Attributes(entry.Pattern, _measure))).ToList();
        return definitions.Count == 0 ? null : new XDocument(new XElement(Office + "document-styles",
            new XAttribute(XNamespace.Xmlns + "office", Office.NamespaceName),
            new XAttribute(XNamespace.Xmlns + "draw", Draw.NamespaceName),
            new XAttribute(Office + "version", "1.3"),
            new XElement(Office + "styles", definitions)));
    }

    public IReadOnlyList<EmbeddedDocumentFile> Files(XDocument content)
    {
        if (Styles(content) is not { } styles) return [];
        using var stream = new MemoryStream();
        styles.Save(stream, SaveOptions.DisableFormatting);
        return [new EmbeddedDocumentFile(StylesPath, stream.ToArray(), "text/xml")];
    }

    public void Attach(XDocument? content, Func<XDocument?> styles)
    {
        if (content is null || content.Annotation<ChartDashIndex>() is not null || !content.Descendants(Style + "graphic-properties").Any(graphic => (string?)graphic.Attribute(Draw + "stroke") == "dash")) return;
        var definitions = (styles()?.Descendants(Draw + StrokeDash) ?? []).Concat(content.Descendants(Draw + StrokeDash));
        content.AddAnnotation(new ChartDashIndex(new ChartStyleIndex(definitions, Draw + "name")));
    }

    public LineDash Read(XElement? graphic)
    {
        if (graphic is null || (string?)graphic.Attribute(Draw + "stroke") != "dash") return LineDash.Solid;
        if ((string?)graphic.Attribute(Draw + StrokeDash) is not { } name || graphic.Document?.Annotation<ChartDashIndex>()?.Definitions.Find(name) is not { } definition) return LineDash.Dash;
        return _patterns.Nearest(_patterns.Read(definition, _measure)) switch
        {
            ShapeStrokeStyle.Dotted => LineDash.Dot,
            ShapeStrokeStyle.DashDot or ShapeStrokeStyle.DashDotDot => LineDash.DashDot,
            _ => LineDash.Dash,
        };
    }

    private static ShapeDashPattern Relative(double dash, int dots, double gap) => new()
    {
        Dots1 = 1,
        Dots1Length = dash,
        Dots2 = dots,
        Dots2Length = 1,
        Distance = gap,
        Relative = true,
    };
}

internal sealed record ChartDashIndex(ChartStyleIndex Definitions);
