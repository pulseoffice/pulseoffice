using PulseOffice.Presentations;
using PulseOffice.Presentations.UI.Design;
using PulseOffice.UI.Controls.Shapes;
using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class Round368LayoutGalleryDesignTests
{
    [Fact]
    public void TheLayoutSampleFillsItsTextPlaceholdersWithPromptsSoTheMasterStylesShow()
    {
        var texts = new FakeTextCatalog();
        var master = new MasterFactory().CreateStandard(new Presentation().Theme);
        var previews = new LayoutPreviews(new SlideRenderer(new DrawingObjectRenderer(), texts), new SlideFactory(), texts, new HeaderFooterResolver());

        var sample = previews.Sample(master.Template(SlideLayout.TitleAndContent));

        var title = sample.Elements.OfType<TextElement>().Single(element => element.Text.Role == PulseOffice.Text.Rich.PlaceholderRole.Title);
        Assert.NotEmpty(title.Text.PlainText);
    }

    [Fact]
    public void TheLayoutRibbonThumbnailCarriesTheDeckFooterSettings()
    {
        var deck = new Presentation();
        deck.Master = new MasterFactory().CreateStandard(deck.Theme);
        deck.HeaderFooter = new HeaderFooterSettings { ShowFooter = true, FooterText = "Talk" };

        var choice = new LayoutChoices(new DeckChoiceNames(new FakeTextCatalog())).Ribbon(deck, null)[0];

        var thumbnail = Assert.IsType<LayoutThumbnail>(choice.Thumbnail);
        Assert.Same(deck.HeaderFooter, thumbnail.HeaderFooter);
    }
}
