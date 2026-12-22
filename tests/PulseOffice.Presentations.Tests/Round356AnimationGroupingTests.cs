using Xunit;

namespace PulseOffice.Presentations.Tests;

public sealed class Round356AnimationGroupingTests
{
    private readonly AnimationParagraphGrouping _grouping = new();

    [Fact]
    public void By_first_level_sub_bullets_fly_in_with_their_parent()
    {
        var effect = new AnimationEffect { Id = "a1", TargetId = "body", Preset = "fly-in" };
        int[] levels = [0, 0, 1, 1, 0];

        var split = _grouping.ByLevel([effect], effect, levels, 1);

        Assert.Equal(
            [AnimationTrigger.OnClick, AnimationTrigger.OnClick, AnimationTrigger.WithPrevious, AnimationTrigger.WithPrevious, AnimationTrigger.OnClick],
            split.Select(item => item.Trigger));
        Assert.Equal(1, _grouping.GroupLevel(split, split[2], levels));

        var regrouped = _grouping.ByLevel(split, split[2], levels, 2);
        Assert.Equal(5, regrouped.Count);
        Assert.All(regrouped.Skip(1), item => Assert.Equal(AnimationTrigger.OnClick, item.Trigger));
        Assert.Equal(2, _grouping.GroupLevel(regrouped, regrouped[1], levels));
    }
}
