using PulseOffice.Foundation.Units;
using PulseOffice.Presentations;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class PptxSlideChromeTests
{
    private readonly SlideChromePlaces _places = new();

    [Fact]
    public void A_place_of_one_slide_survives_and_the_others_stay_inherited()
    {
        var themes = new ThemeCatalog();
        var masters = new MasterFactory();
        var master = masters.CreateStandard(themes.Default, SlideSize.Widescreen);
        var deck = new Presentation { Theme = themes.Default, Master = master, Size = SlideSize.Widescreen };
        for (var index = 0; index < 2; index++) deck.AddExisting(new SlideFactory().Create(deck.NextId(), master, SlideLayout.TitleOnly));
        deck.HeaderFooter = new HeaderFooterSettings { ShowDate = true, ShowFooter = true, FooterText = "Foot", ShowSlideNumber = true, ShowOnTitleSlide = true };
        var standard = _places.Of(master, deck.Slides[0], ChromeKind.Footer, deck.Size);
        var own = standard with
        {
            Bounds = new DocumentRect(new Twip(600), new Twip(300), new Twip(3000), new Twip(600)),
            Seed = standard.Seed with { Align = TextAlign.Right, FontSize = 20, Bold = true, Color = 0xFFC0392B },
        };
        deck.Slides[0].Chrome = [own];
        using var buffer = new MemoryStream();
        Assert.True(new PptxWriter().Write(deck, buffer).Succeeded);
        buffer.Position = 0;

        var back = new PptxReader(themes, masters).Read(buffer).Value!;

        var read = Assert.Single(back.Slides[0].Chrome);
        Assert.True(_places.Same(own, read), $"{read.Bounds} {read.Seed}");
        Assert.Empty(back.Slides[1].Chrome);
        Assert.Equal(deck.HeaderFooter, back.HeaderFooter);
        Assert.All(back.Slides, slide => Assert.Null(slide.HeaderFooter));
        Assert.All(back.Slides, slide => Assert.Single(slide.Elements));
    }
}
