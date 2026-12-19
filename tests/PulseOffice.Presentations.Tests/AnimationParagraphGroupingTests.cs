using PulseOffice.Presentations;
using Xunit;

namespace PulseOffice.Presentations.Tests;

public sealed class AnimationParagraphGroupingTests
{
    private readonly AnimationParagraphGrouping _grouping = new();

    [Fact]
    public void By_paragraph_splits_one_effect_and_as_one_object_joins_it_back()
    {
        var other = new AnimationEffect { Id = "a0", TargetId = "pic" };
        var text = new AnimationEffect { Id = "a1", TargetId = "body", Preset = "fade", Trigger = AnimationTrigger.WithPrevious };

        var split = _grouping.ByParagraph([other, text], text, 3);

        Assert.Equal(["a0", "a1", "a1.p1", "a1.p2"], split.Select(effect => effect.Id));
        Assert.Equal([null, 0, 1, 2], split.Select(effect => effect.Paragraph));
        Assert.Equal(AnimationTrigger.WithPrevious, split[1].Trigger);
        Assert.Equal(AnimationTrigger.OnClick, split[2].Trigger);

        var joined = _grouping.AsOneObject(split, split[3]);
        Assert.Equal(["a0", "a1"], joined.Select(effect => effect.Id));
        Assert.Null(joined[1].Paragraph);
    }

    [Fact]
    public void Paragraph_effects_give_each_paragraph_its_own_visual()
    {
        var scheduler = new AnimationScheduler();
        var schedule = scheduler.Schedule(
        [
            new AnimationEffect { Id = "a1", TargetId = "body", Paragraph = 0, Preset = "appear", DurationMs = 0 },
            new AnimationEffect { Id = "a2", TargetId = "body", Paragraph = 1, Preset = "appear", DurationMs = 0 },
        ]);

        var before = scheduler.VisualAt("body", schedule, -1);
        Assert.True(before.Opacity >= 1);
        Assert.True(before.OfParagraph(0).Opacity <= 0.001);
        Assert.True(before.OfParagraph(1).Opacity <= 0.001);
        Assert.True(before.OfParagraph(2).Opacity >= 1);

        var first = scheduler.VisualAt("body", schedule, schedule[0].EndMs);
        Assert.True(first.OfParagraph(0).Opacity >= 1);
        Assert.True(first.OfParagraph(1).Opacity <= 0.001);
    }

    [Fact]
    public void A_paragraph_layer_keeps_only_that_paragraph_visible()
    {
        var reveal = new TextIterationReveal();
        var visible = reveal.Visible("ab\ncd", new TextReveal(TextIterationUnit.Paragraph, false, false, 0, 0, Layer: new HashSet<int> { 1 }));
        Assert.Equal([false, false, false, true, true], visible);
    }
}
