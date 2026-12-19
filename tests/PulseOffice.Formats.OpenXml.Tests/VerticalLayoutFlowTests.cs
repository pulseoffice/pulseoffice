using PulseOffice.Formats.Odf;
using PulseOffice.Presentations;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class VerticalLayoutFlowTests
{
    private readonly IThemeCatalog _themes = new ThemeCatalog();
    private readonly IMasterFactory _masters = new MasterFactory();

    private Presentation Sample()
    {
        var theme = _themes.Find("Slate")!;
        var master = _masters.CreateStandard(theme);
        var deck = new Presentation { Theme = theme, Master = master, Size = SlideSize.Widescreen };
        deck.AddExisting(new SlideFactory().Create(deck.NextId(), master, SlideLayout.VerticalTitleAndText));
        return deck;
    }

    private static IEnumerable<TextFlow> Flows(Presentation deck) =>
        deck.Slides[0].Elements.OfType<TextElement>().Select(element => element.Text.Frame.Layout.Flow);

    [Fact]
    public void Vertical_layout_placeholders_flow_vertically_and_cross_ODP_and_PPTX()
    {
        Assert.All(Flows(Sample()), flow => Assert.Equal(TextFlow.Vertical, flow));

        using var pptx = new MemoryStream();
        Assert.True(new PptxWriter().Write(Sample(), pptx).Succeeded);
        pptx.Position = 0;
        Assert.All(Flows(new PptxReader(_themes, _masters).Read(pptx).Value!), flow => Assert.Equal(TextFlow.Vertical, flow));

        using var odp = new MemoryStream();
        Assert.True(new OdpWriter().Write(Sample(), odp).Succeeded);
        odp.Position = 0;
        Assert.All(Flows(new OdpReader(_themes, _masters).Read(odp).Value!), flow => Assert.Equal(TextFlow.Vertical, flow));
    }
}
