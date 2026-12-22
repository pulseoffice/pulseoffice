using System.IO.Compression;
using System.Xml.Linq;
using PulseOffice.Document.Embedding;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Foundation.Units;
using PulseOffice.Presentations;
using Xunit;

namespace PulseOffice.Formats.Odf.Tests;

public sealed class Round348BevelTests
{
    private static readonly XNamespace Draw = "urn:oasis:names:tc:opendocument:xmlns:drawing:1.0";
    private static readonly XNamespace Style = "urn:oasis:names:tc:opendocument:xmlns:style:1.0";

    [Fact]
    public void Bevel_leaves_extrusion_attributes_off_the_graphic_properties_and_survives()
    {
        var themes = new ThemeCatalog();
        var masters = new MasterFactory();
        var theme = themes.Find("Light")!;
        var master = masters.CreateStandard(theme);
        var deck = new Presentation { Theme = theme, Master = master };
        var slide = new SlideFactory().Create(deck.NextId(), master, SlideLayout.Blank);
        deck.AddExisting(slide);
        slide.Add(new ObjectElement
        {
            Id = "s1",
            Bounds = new DocumentRect(new Twip(1000), new Twip(1000), new Twip(4000), new Twip(3000)),
            Content = new ShapeObject
            {
                Id = "s1", Shape = ShapeKind.Rectangle,
                Style = ShapeStyle.Default with { Bevel = new ShapeBevel { Style = BevelStyle.Round, Depth = Twip.FromPoints(4) } },
            },
        });

        using var buffer = new MemoryStream();
        Assert.True(new OdpWriter().Write(deck, buffer).Succeeded);
        buffer.Position = 0;
        using (var archive = new ZipArchive(buffer, ZipArchiveMode.Read, leaveOpen: true))
        using (var content = archive.GetEntry("content.xml")!.Open())
            Assert.DoesNotContain(XDocument.Load(content).Descendants(Style + "graphic-properties").Attributes(),
                attribute => attribute.Name.Namespace == Draw && attribute.Name.LocalName.StartsWith("extrusion", StringComparison.Ordinal));

        buffer.Position = 0;
        var back = new OdpReader(themes, masters).Read(buffer).Value!;
        var shape = back.Slides[0].Elements.OfType<ObjectElement>().Select(o => o.Content).OfType<ShapeObject>().Single();
        Assert.True(shape.Style.Bevel.Enabled);
        Assert.Equal(4, shape.Style.Bevel.Depth.ToPoints(), 1);
    }
}
