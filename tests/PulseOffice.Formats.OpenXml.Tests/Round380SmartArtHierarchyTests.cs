using System.IO.Compression;
using System.Xml.Linq;
using PulseOffice.Formats.OpenXml.Diagrams;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round380SmartArtHierarchyTests
{
    private static readonly XNamespace Drawing = "http://schemas.openxmlformats.org/drawingml/2006/main";
    private static readonly XNamespace Shapes = "http://schemas.microsoft.com/office/drawing/2008/diagram";
    private const string Assistant = "{819F243A-D3B6-4E91-AF5E-691A813F59DF}";

    private static XDocument Part(ZipArchive archive, string name)
    {
        using var stream = archive.GetEntry("ppt/diagrams/" + name)!.Open();
        return XDocument.Load(stream);
    }

    private static List<XElement> Generated()
    {
        using var archive = ZipFile.OpenRead(Path.Combine(AppContext.BaseDirectory, "Fixtures", "PowerPoint", "smartart-org-chart.pptx"));
        var sources = new DiagramSources(Part(archive, "data1.xml"), Part(archive, "layout1.xml"), Part(archive, "colors1.xml"), Part(archive, "quickStyle1.xml"));
        return new DiagramDrawingGenerator().Generate(sources, 8_000_000, 5_000_000);
    }

    private static double Top(XElement shape) => (double)shape.Element(Shapes + "spPr")!.Element(Drawing + "xfrm")!.Element(Drawing + "off")!.Attribute("y")!;

    [Fact]
    public void The_org_chart_joins_its_boxes_with_connectors_and_puts_the_assistant_above_the_employees()
    {
        var shapes = Generated();

        var connectors = shapes.Where(shape => shape.Descendants(Drawing + "custGeom").Any()).ToList();
        Assert.Equal(3, connectors.Count);
        Assert.All(connectors, connector => Assert.True(connector.Descendants(Drawing + "lnTo").Count() >= 2));

        var boxes = shapes.Except(connectors).Where(shape => shape.Descendants(Drawing + "prstGeom").Any()).ToList();
        var assistant = boxes.Where(shape => (string?)shape.Attribute("modelId") == Assistant).ToList();
        Assert.NotEmpty(assistant);
        Assert.True(assistant.Min(Top) < boxes.Max(Top));
    }
}
