using Xunit;

namespace PulseOffice.Presentations.Tests;

public sealed class Round380AnimationMotionTests
{
    private readonly AnimationMotions _motions = new();
    private readonly AnimationScheduler _scheduler = new();

    [Fact]
    public void Every_preset_of_the_editor_has_its_own_motion_and_not_the_fallback()
    {
        var registry = new AnimationPresetRegistry();
        foreach (var category in new[] { AnimationCategory.Entrance, AnimationCategory.Emphasis, AnimationCategory.Exit, AnimationCategory.MotionPath })
            foreach (var preset in registry.Presets(category))
                Assert.True(_motions.Knows(category, preset), $"{category} {preset}");
    }

    [Theory]
    [InlineData("blinds", RevealShape.Blinds)]
    [InlineData("checkerboard", RevealShape.Checkerboard)]
    [InlineData("circle", RevealShape.Circle)]
    [InlineData("wipe", RevealShape.Wipe)]
    public void Shaped_entrances_reveal_by_their_shape_in_the_show(string preset, RevealShape shape)
    {
        var visual = Midway(new AnimationEffect { Id = "e", TargetId = "a", Preset = preset });

        Assert.Equal(shape, visual.Clip?.Shape);
        Assert.Equal(1, visual.Opacity, 3);
    }

    [Fact]
    public void Fly_in_starts_off_the_slide_on_the_chosen_side()
    {
        var left = _scheduler.VisualAt("a", _scheduler.Schedule([new AnimationEffect { Id = "e", TargetId = "a", Preset = "fly-in", Subtype = "from-left", DurationMs = 400 }]), 0);

        Assert.Equal(-1, left.SlideShiftX, 3);
        Assert.Equal(0, left.SlideShiftY, 3);
    }

    [Fact]
    public void Emphasis_spin_and_teeter_move_in_the_show()
    {
        Assert.NotEqual(0, Midway(new AnimationEffect { Id = "e", TargetId = "a", Category = AnimationCategory.Emphasis, Preset = "spin" }).Rotation);
        Assert.NotEqual(0, Midway(new AnimationEffect { Id = "e", TargetId = "a", Category = AnimationCategory.Emphasis, Preset = "teeter" }, 0.1).Rotation);
    }

    [Fact]
    public void A_reveal_area_grows_with_the_progress()
    {
        var areas = new RevealAreas();

        Assert.Equal(6, areas.Of(RevealShape.Blinds, 0.5, "horizontal")!.Polygons.Count);
        Assert.True(areas.Of(RevealShape.Circle, 0.5, "in")!.EvenOdd);
        Assert.Null(areas.Of(RevealShape.Whole, 0.5, null));
    }

    private ElementVisual Midway(AnimationEffect effect, double share = 0.5)
    {
        var schedule = _scheduler.Schedule([effect with { DurationMs = 1000 }]);
        return _scheduler.VisualAt("a", schedule, schedule[0].StartMs + (int)(1000 * share));
    }
}
