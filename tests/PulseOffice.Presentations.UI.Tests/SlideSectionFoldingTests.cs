using PulseOffice.Presentations;
using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class SlideSectionFoldingTests
{
    private readonly Presentation _deck = new();
    private readonly SlideStripLayout _layout = new();

    public SlideSectionFoldingTests()
    {
        var factory = new SlideFactory();
        _deck.Master = new MasterFactory().CreateStandard(_deck.Theme);
        for (var i = 0; i < 4; i++) _deck.AddExisting(factory.Create(_deck.NextId(), _deck.Master, SlideLayout.Blank));
        _deck.Slides[0].SectionName = "A";
        _deck.Slides[2].SectionName = "B";
    }

    private string Shown(Slide? current) =>
        string.Join(",", _layout.Items(_deck, current).Select(item => item.Header?.Name ?? item.SlideIndex.ToString()));

    [Fact]
    public void A_folded_section_hides_its_slides_and_unfolds_for_the_current_slide()
    {
        var changes = 0;
        _layout.FoldingChanged += (_, _) => changes++;
        var b = _layout.Items(_deck, null).First(item => item.Header?.Name == "B").Header!;

        _layout.Toggle(b);
        Assert.Equal("A,0,1,B", Shown(_deck.Slides[0]));

        _layout.FoldAll(_deck);
        Assert.Equal("A,0,1,B", Shown(_deck.Slides[1]));
        Assert.Equal("A,0,1,B", Shown(_deck.Slides[0]));

        _layout.UnfoldAll();
        Assert.Equal("A,0,1,B,2,3", Shown(null));
        Assert.Equal(3, changes);
    }
}
