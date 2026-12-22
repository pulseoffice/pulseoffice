using PulseOffice.Presentations;
using Xunit;

namespace PulseOffice.Formats.Odf.Tests;

public sealed class Round356SlideHeaderFooterTests
{
    private readonly IThemeCatalog _themes = new ThemeCatalog();
    private readonly IMasterFactory _masters = new MasterFactory();

    [Fact]
    public void A_slide_of_its_own_header_and_footer_survives_odp()
    {
        var master = _masters.CreateStandard(_themes.Default);
        var deck = new PulseOffice.Presentations.Presentation { Theme = _themes.Default, Master = master };
        var factory = new SlideFactory();
        deck.AddExisting(factory.Create(deck.NextId(), master, SlideLayout.TitleAndContent));
        deck.AddExisting(factory.Create(deck.NextId(), master, SlideLayout.TitleAndContent));
        deck.HeaderFooter = new HeaderFooterSettings { ShowFooter = true, FooterText = "Ufficio", ShowSlideNumber = true, ShowOnTitleSlide = true };
        deck.Slides[1].HeaderFooter = new HeaderFooterSettings { ShowFooter = true, FooterText = "Grazie", ShowOnTitleSlide = true };
        var buffer = new MemoryStream();
        Assert.True(new OdpWriter().Write(deck, buffer).Succeeded);
        buffer.Position = 0;

        var read = new OdpReader(_themes, _masters).Read(buffer).Value!;

        Assert.Null(read.Slides[0].HeaderFooter);
        Assert.Equal("Grazie", read.Slides[1].HeaderFooter?.FooterText);
        Assert.False(read.Slides[1].HeaderFooter!.ShowSlideNumber);
    }
}
