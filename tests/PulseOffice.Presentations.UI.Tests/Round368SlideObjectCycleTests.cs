using PulseOffice.Presentations;
using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class Round368SlideObjectCycleTests
{
    private readonly ISlideObjectCycle _cycle = new SlideObjectCycle();

    private static Slide TitleAndContent()
    {
        var master = new MasterFactory().CreateStandard(new Presentation().Theme);
        return new SlideFactory().Create("s1", master, SlideLayout.TitleAndContent);
    }

    [Fact]
    public void TabFromNothingPicksTheFirstPlaceholderAndWrapsBothWays()
    {
        var slide = TitleAndContent();
        var count = slide.Elements.Count(element => !element.Hidden);

        var first = _cycle.Next(slide, null, backwards: false)!;
        var last = _cycle.Next(slide, null, backwards: true)!;

        Assert.Equal(PulseOffice.Text.Rich.PlaceholderRole.Title, Assert.IsType<TextElement>(first).Text.Role);
        Assert.Same(first, _cycle.Next(slide, last.Id, backwards: false));
        Assert.Same(last, _cycle.Next(slide, first.Id, backwards: true));
        var seen = new HashSet<string> { first.Id };
        for (var at = first; seen.Count < count; seen.Add(at.Id)) at = _cycle.Next(slide, at.Id, backwards: false)!;
        Assert.Equal(count, seen.Count);
    }
}
