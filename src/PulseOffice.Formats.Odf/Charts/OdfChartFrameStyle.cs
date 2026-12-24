using System.Xml.Linq;

namespace PulseOffice.Formats.Odf;

public sealed class OdfChartFrameStyle
{
    private static readonly XNamespace Style = OdfPackage.Namespaces.Style;
    private static readonly XNamespace Draw = OdfPackage.Namespaces.Draw;

    public XElement Declaration(string name) =>
        new(Style + "style",
            new XAttribute(Style + "name", name),
            new XAttribute(Style + "family", "graphic"),
            new XElement(Style + "graphic-properties",
                new XAttribute(Draw + "fill", "none"),
                new XAttribute(Draw + "stroke", "none")));
}
