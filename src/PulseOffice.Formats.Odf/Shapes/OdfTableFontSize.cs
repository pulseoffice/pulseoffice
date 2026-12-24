using System.Globalization;
using System.Xml.Linq;

namespace PulseOffice.Formats.Odf;

internal sealed class OdfTableFontSize
{
    private static readonly XNamespace Style = OdfPackage.Namespaces.Style;
    private static readonly XNamespace Fo = OdfPackage.Namespaces.Fo;
    private static readonly XNamespace Text = OdfPackage.Namespaces.Text;
    private static readonly XNamespace Table = OdfPackage.Namespaces.Table;

    public const double PresentationDefault = 18;

    private const double MinimumFontSize = 1;
    private const double MaximumFontSize = 4000;

    private readonly OdfMeasure _measure = new();

    public void Write(XElement table, double size, string name, XElement automaticStyles)
    {
        var points = $"{_measure.Number(size)}pt";
        var shared = false;
        foreach (var paragraph in Paragraphs(table))
        {
            var own = (string?)paragraph.Attribute(Text + "style-name") is { } styleName
                ? automaticStyles.Elements(Style + "style").FirstOrDefault(candidate => (string?)candidate.Attribute(Style + "name") == styleName)
                : null;
            if (own is not null)
            {
                var characters = own.Element(Style + "text-properties");
                if (characters is null) own.Add(characters = new XElement(Style + "text-properties"));
                if (characters.Attribute(Fo + "font-size") is null) characters.Add(new XAttribute(Fo + "font-size", points));
                continue;
            }
            if (!shared)
            {
                automaticStyles.Add(new XElement(Style + "style",
                    new XAttribute(Style + "name", name),
                    new XAttribute(Style + "family", "paragraph"),
                    new XElement(Style + "text-properties", new XAttribute(Fo + "font-size", points))));
                shared = true;
            }
            paragraph.SetAttributeValue(Text + "style-name", name);
        }
    }

    public double Read(XElement table, IReadOnlyDictionary<string, XElement>? styles) =>
        Paragraphs(table).Select(paragraph => SizeOf(paragraph, styles))
            .GroupBy(size => size).OrderByDescending(group => group.Count()).ThenBy(group => group.Key)
            .Select(group => group.Key).DefaultIfEmpty(PresentationDefault).First();

    private IEnumerable<XElement> Paragraphs(XElement table) =>
        table.Descendants(Table + "table-cell").Elements().Where(element => element.Name == Text + "p" || element.Name == Text + "h");

    private double SizeOf(XElement paragraph, IReadOnlyDictionary<string, XElement>? styles) =>
        (string?)paragraph.Attribute(Text + "style-name") is { } name
        && (string?)styles?.GetValueOrDefault(name)?.Element(Style + "text-properties")?.Attribute(Fo + "font-size") is { } value
        && value.EndsWith("pt", StringComparison.Ordinal)
        && double.TryParse(value[..^2], NumberStyles.Float, CultureInfo.InvariantCulture, out var points)
        && points is >= MinimumFontSize and <= MaximumFontSize
            ? points
            : PresentationDefault;
}
