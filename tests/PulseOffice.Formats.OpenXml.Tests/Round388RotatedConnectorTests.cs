using PulseOffice.Drawing.Shapes;
using PulseOffice.Foundation.Units;
using PulseOffice.Presentations;
using Xunit;
using P = DocumentFormat.OpenXml.Presentation;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round388RotatedConnectorTests
{
    private const string Rotated = """
        <p:cxnSp xmlns:p="http://schemas.openxmlformats.org/presentationml/2006/main" xmlns:a="http://schemas.openxmlformats.org/drawingml/2006/main">
          <p:nvCxnSpPr><p:cNvPr id="16" name="c"/><p:cNvCxnSpPr><a:stCxn id="15" idx="2"/><a:endCxn id="14" idx="0"/></p:cNvCxnSpPr><p:nvPr/></p:nvCxnSpPr>
          <p:spPr><a:xfrm rot="5400000"><a:off x="0" y="127000"/><a:ext cx="254000" cy="127000"/></a:xfrm><a:prstGeom prst="bentConnector3"><a:avLst/></a:prstGeom></p:spPr>
        </p:cxnSp>
        """;

    [Fact]
    public void A_rotated_elbow_is_read_in_slide_orientation_without_rotation()
    {
        var reader = new DeckConnectionShapeReader(new XlsxShapeStyleMapper(), new ConnectorPresetPaths(), new OoxmlConnectionSites());

        var element = reader.Read(new P.ConnectionShape(Rotated), "c")!;

        Assert.Equal(0, element.RotationDegrees);
        Assert.Equal(new DocumentRect(new Twip(100), new Twip(100), new Twip(200), new Twip(400)), element.Bounds);
        var ends = new SegmentEnds().Of(((ConnectorObject)element.Content).Path).ToList();
        Assert.Equal(new ShapePoint(1, 0), ends[0]);
        Assert.Equal(new ShapePoint(0, 1), ends[^1]);
    }

    [Fact]
    public void Rerouting_a_rotated_connector_clears_its_rotation()
    {
        var slide = new Slide("s", SlideLayout.Blank);
        slide.Add(new ObjectElement { Id = "a", Bounds = new DocumentRect(new Twip(0), new Twip(0), new Twip(100), new Twip(100)), Content = new ShapeObject { Id = "a", Shape = ShapeKind.Rectangle } });
        slide.Add(new ObjectElement { Id = "b", Bounds = new DocumentRect(new Twip(0), new Twip(500), new Twip(100), new Twip(100)), Content = new ShapeObject { Id = "b", Shape = ShapeKind.Rectangle } });
        slide.Add(new ObjectElement
        {
            Id = "c", RotationDegrees = 90, ZOrder = 2,
            Content = new ConnectorObject { Id = "c", Shape = ConnectorKind.Elbow, Start = new ConnectorEndpoint("a", ConnectorSite.Automatic), End = new ConnectorEndpoint("b", ConnectorSite.Automatic) },
        });

        new DeckConnectors(new ConnectorFramer()).Reroute(slide);

        Assert.Equal(0, slide.Elements.Single(e => e.Id == "c").RotationDegrees);
    }
}
