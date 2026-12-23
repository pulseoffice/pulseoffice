using Xunit;

namespace PulseOffice.Presentations.Tests;

public sealed class Round388GalleryAnimationsTests
{
    [Fact]
    public void Group_members_not_yet_animated_follow_the_replaced_member_with_previous()
    {
        IReadOnlyList<AnimationEffect> current =
        [
            new() { Id = "1", TargetId = "hex", Category = AnimationCategory.Entrance, Preset = "fly" },
            new() { Id = "2", TargetId = "title", Category = AnimationCategory.Entrance, Preset = "circle", Trigger = AnimationTrigger.AfterPrevious },
        ];
        IReadOnlyList<AnimationEffect> chosen =
        [
            new() { Id = "3", TargetId = "hex", Category = AnimationCategory.Emphasis, Preset = "spin", Trigger = AnimationTrigger.AfterPrevious },
            new() { Id = "3-1", TargetId = "rect", Category = AnimationCategory.Emphasis, Preset = "spin", Trigger = AnimationTrigger.WithPrevious },
        ];

        var result = new GalleryAnimations().Apply(current, chosen);

        Assert.Equal(["hex", "rect", "title"], result.Select(effect => effect.TargetId));
        Assert.Equal(AnimationTrigger.OnClick, result[0].Trigger);
        Assert.Equal("spin", result[0].Preset);
        Assert.Equal(AnimationTrigger.WithPrevious, result[1].Trigger);
    }
}
