using PulseOffice.Presentations;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Presentations.Tests;

public sealed class AnimationPanelModelTests
{
    private readonly IAnimationSubtypeTable _subtypes = new AnimationSubtypeTable();

    private AnimationEffect Effect(TextIterationUnit? by, NativeAnimation? native = null) => new()
    {
        Id = "e1",
        TargetId = "t1",
        Category = AnimationCategory.Entrance,
        Preset = "fade",
        DurationMs = 1000,
        TextBy = by,
        Native = native,
    };

    [Fact]
    public void Fly_in_offers_eight_directions_and_its_exit_goes_towards_them()
    {
        Assert.Equal(8, _subtypes.Directions(AnimationCategory.Entrance, 2).Count);
        Assert.Equal("from-top", _subtypes.Directions(AnimationCategory.Entrance, 2)[0]);
        Assert.Equal("to-top", _subtypes.Directions(AnimationCategory.Exit, 2)[0]);
    }

    [Fact]
    public void Effects_without_directions_and_emphasis_offer_none()
    {
        Assert.Empty(_subtypes.Directions(AnimationCategory.Entrance, 10));
        Assert.Empty(_subtypes.Directions(AnimationCategory.Emphasis, 2));
    }

    [Fact]
    public void Every_offered_direction_crosses_to_ooxml_and_back()
    {
        foreach (var direction in _subtypes.Directions(AnimationCategory.Entrance, 16))
            Assert.Equal(direction, _subtypes.FromOoxml(AnimationCategory.Entrance, 16, _subtypes.ToOoxml(AnimationCategory.Entrance, 16, direction)));
    }

    [Fact]
    public void A_chosen_text_unit_overrides_the_native_iteration_and_its_xml()
    {
        var native = new NativeAnimation(NativeAnimation.Ooxml, "<x/>", AnimationCategory.Entrance, "fade", null, 1000, 1, null,
            new AnimationBehaviours { IterateType = "by-letter", IterateInterval = 0.2 });
        var reveal = new TextIterationReveal();

        Assert.NotNull(Effect(null, native).CurrentNative);
        Assert.Null(Effect(TextIterationUnit.Word, native).CurrentNative);
        Assert.Equal(TextIterationUnit.Word, reveal.UnitOf(Effect(TextIterationUnit.Word, native)));
        Assert.Equal(TextIterationUnit.Letter, reveal.UnitOf(Effect(null, native)));
    }

    [Fact]
    public void The_resolver_writes_the_chosen_text_unit_into_the_behaviours()
    {
        var resolver = new AnimationBehaviourResolver();

        var word = resolver.Resolve(Effect(TextIterationUnit.Word));
        var whole = resolver.Resolve(Effect(TextIterationUnit.None));

        Assert.Equal("by-word", word.IterateType);
        Assert.True(word.IterateInterval > 0);
        Assert.Null(whole.IterateType);
    }

    [Fact]
    public void Iterating_by_word_without_a_native_interval_still_spreads_the_words()
    {
        var slide = new Slide("s", SlideLayout.Blank);
        slide.Add(new TextElement { Id = "t1", Text = new RichText(PlaceholderRole.Body, [new TextParagraph("a b c")]) });
        slide.AddAnimation(Effect(TextIterationUnit.Word) with { Trigger = AnimationTrigger.WithPrevious });

        var schedule = new AnimationScheduler().Schedule(slide);

        Assert.True(schedule[0].EndMs - schedule[0].StartMs > 1000);
    }
}
