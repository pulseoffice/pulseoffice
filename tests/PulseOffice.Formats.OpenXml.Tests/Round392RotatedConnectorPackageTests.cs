using DocumentFormat.OpenXml.Packaging;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Foundation.Units;
using PulseOffice.Presentations;
using Xunit;
using P = DocumentFormat.OpenXml.Presentation;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round392RotatedConnectorPackageTests
{
    private readonly IThemeCatalog _themes = new ThemeCatalog();
    private readonly IMasterFactory _masters = new MasterFactory();

    private Presentation Deck()
    {
        var theme = _themes.Default;
        var master = _masters.CreateStandard(theme);
        var deck = new Presentation { Theme = theme, Master = master, Size = SlideSize.Widescreen };
        var slide = new SlideFactory().Create(deck.NextId(), master, SlideLayout.Blank);
        slide.Add(new ObjectElement
        {
            Id = "c",
            Bounds = new DocumentRect(new Twip(1000), new Twip(1000), new Twip(2000), new Twip(1000)),
            Content = new ConnectorObject { Id = "c", Shape = ConnectorKind.Elbow },
        });
        deck.AddExisting(slide);
        return deck;
    }

    private static ObjectElement Connector(Presentation deck) =>
        deck.Slides.SelectMany(slide => slide.Elements).OfType<ObjectElement>().Single(element => element.Content is ConnectorObject);

    [Fact]
    public void A_rotated_connector_read_from_a_whole_package_carries_no_rotation_and_is_saved_unturned()
    {
        using var buffer = new MemoryStream();
        Assert.True(new PptxWriter().Write(Deck(), buffer).Succeeded);
        using (var document = PresentationDocument.Open(buffer, true))
        {
            var connection = document.PresentationPart!.SlideParts.SelectMany(part => part.Slide!.Descendants<P.ConnectionShape>()).Single();
            connection.ShapeProperties!.Transform2D!.Rotation = 5400000;
        }

        buffer.Position = 0;
        var deck = new PptxReader(_themes, _masters).Read(buffer).Value!;
        Assert.Equal(0, Connector(deck).RotationDegrees);

        using var saved = new MemoryStream();
        Assert.True(new PptxWriter().Write(deck, saved).Succeeded);
        using var again = PresentationDocument.Open(saved, false);
        var rotation = again.PresentationPart!.SlideParts.SelectMany(part => part.Slide!.Descendants<P.ConnectionShape>()).Single().ShapeProperties!.Transform2D!.Rotation;
        Assert.Null(rotation);
    }
}
