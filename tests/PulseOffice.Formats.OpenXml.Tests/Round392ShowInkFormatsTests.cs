using PulseOffice.Drawing.Freeform;
using PulseOffice.Formats.Odf;
using PulseOffice.Foundation.Units;
using PulseOffice.Presentations;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round392ShowInkFormatsTests
{
    private readonly IThemeCatalog _themes = new ThemeCatalog();
    private readonly IMasterFactory _masters = new MasterFactory();

    private Presentation Deck()
    {
        var theme = _themes.Default;
        var master = _masters.CreateStandard(theme);
        var deck = new Presentation { Theme = theme, Master = master, Size = SlideSize.Widescreen };
        var slide = new SlideFactory().Create(deck.NextId(), master, SlideLayout.Blank);
        var stroke = new ShowInkStroke([new DocumentPoint(new Twip(1000), new Twip(1000)), new DocumentPoint(new Twip(3000), new Twip(1500)), new DocumentPoint(new Twip(4000), new Twip(1200))], "#FFE600", new Twip(180), 0.4);
        slide.Add(new ShowInkShapes().Shape("ink", stroke, 1)!);
        deck.AddExisting(slide);
        return deck;
    }

    private static FreeformObject Ink(Presentation deck) =>
        deck.Slides.SelectMany(slide => slide.Elements).OfType<ObjectElement>().Select(element => element.Content).OfType<FreeformObject>().Single();

    [Fact]
    public void Kept_show_ink_crosses_pptx_and_odp_as_a_translucent_open_path()
    {
        using var pptx = new MemoryStream();
        Assert.True(new PptxWriter().Write(Deck(), pptx).Succeeded);
        pptx.Position = 0;
        var fromPptx = Ink(new PptxReader(_themes, _masters).Read(pptx).Value!);

        using var odp = new MemoryStream();
        Assert.True(new OdpWriter().Write(Deck(), odp).Succeeded);
        odp.Position = 0;
        var fromOdp = Ink(new OdpReader(_themes, _masters).Read(odp).Value!);

        foreach (var ink in new[] { fromPptx, fromOdp })
        {
            Assert.Equal(0.4, ink.Style.Line.Opacity, 2);
            Assert.Equal("#FFE600", ink.Style.Line.ColorHex, ignoreCase: true);
            Assert.False(ink.Path.Figures.Single().Closed);
            Assert.Equal(3, ink.Path.Figures.Single().Nodes.Count);
        }
    }
}
