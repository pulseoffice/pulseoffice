using Xunit;

namespace PulseOffice.Presentations.Tests;

public sealed class Round348MotionPathPresetsTests
{
    [Fact]
    public void Every_motion_path_preset_has_a_native_identifier_and_a_drawn_path()
    {
        var registry = new AnimationPresetRegistry();
        var paths = new MotionPaths();
        var presets = registry.Presets(AnimationCategory.MotionPath);

        Assert.True(presets.Count >= 15);
        foreach (var preset in presets.Where(preset => preset != "curve"))
        {
            Assert.StartsWith("ooo-motionpath-", registry.OdfPresetId(AnimationCategory.MotionPath, preset), StringComparison.Ordinal);
            Assert.True(paths.Points(new AnimationEffect { Id = "e", TargetId = "t", Category = AnimationCategory.MotionPath, Preset = preset }).Count > 1, preset);
        }
    }
}
