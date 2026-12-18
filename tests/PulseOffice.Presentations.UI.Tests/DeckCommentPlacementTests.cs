using PulseOffice.Foundation.Units;
using PulseOffice.Presentations;
using PulseOffice.Presentations.UI;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class DeckCommentPlacementTests
{
    private readonly IDeckCommentPlacement _placement = new DeckCommentPlacement();

    private static readonly SlideSize Size = new(new Twip(10000), new Twip(6000));

    private static TextElement Element(int x, int width) => new()
    {
        Text = new RichText(PlaceholderRole.Free, [new TextParagraph("x")]),
        Id = "a",
        Bounds = new DocumentRect(new Twip(x), new Twip(800), new Twip(width), new Twip(500)),
    };

    [Fact]
    public void A_click_on_the_slide_places_the_comment_there()
    {
        var point = new DocumentPoint(new Twip(4000), new Twip(3000));

        Assert.Equal(point, _placement.Place(Size, point, Element(100, 100)));
    }

    [Fact]
    public void Without_a_click_the_comment_goes_to_the_selected_object_corner_inside_the_slide()
    {
        Assert.Equal(new DocumentPoint(new Twip(2000), new Twip(800)), _placement.Place(Size, null, Element(1000, 1000)));
        Assert.Equal(10000 - DeckCommentPlacement.Margin.Value, _placement.Place(Size, new DocumentPoint(new Twip(-5), new Twip(0)), Element(9000, 5000)).X.Value);
    }

    [Fact]
    public void Without_click_or_selection_it_keeps_the_corner_margin()
    {
        Assert.Equal(new DocumentPoint(DeckCommentPlacement.Margin, DeckCommentPlacement.Margin), _placement.Place(Size, null, null));
    }
}
