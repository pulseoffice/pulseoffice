using Xunit;

namespace PulseOffice.Presentations.Tests;

public sealed class Round365OutlineMatchingTests
{
    private readonly IDeckOutlineText _outline = new DeckOutlineText();
    private readonly IOutlineSlideMatching _matching = new OutlineSlideMatching();

    [Fact]
    public void Typing_a_title_into_the_first_of_untitled_slides_keeps_every_slide_in_place()
    {
        var original = Enumerable.Range(0, 3).Select(_ => new OutlineEntry(string.Empty, [])).ToList();

        var matches = _matching.Match(original, [new("Titolo A", [new OutlineLine(1, "punto uno")]), new(string.Empty, []), new(string.Empty, [])]);

        Assert.Equal(new int?[] { 0, 1, 2 }, matches);
    }

    [Fact]
    public void Equal_titled_slides_with_equal_bodies_stay_paired_by_position()
    {
        var matches = _matching.Match(_outline.Parse("Same\nSame\nSame\nOther"), _outline.Parse("Changed\nSame\nSame\nOther"));

        Assert.Equal(new int?[] { 0, 1, 2, 3 }, matches);
    }

    [Fact]
    public void A_title_typed_between_untitled_slides_keeps_the_neighbours_in_place()
    {
        var original = new List<OutlineEntry> { new("Start", []), new(string.Empty, []), new(string.Empty, []), new("End", []) };

        var matches = _matching.Match(original, [new("Start", []), new(string.Empty, []), new("Middle", []), new("End", [])]);

        Assert.Equal(new int?[] { 0, 1, 2, 3 }, matches);
    }
}
