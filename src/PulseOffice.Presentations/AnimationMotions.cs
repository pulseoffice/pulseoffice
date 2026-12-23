namespace PulseOffice.Presentations;

public enum RevealShape
{
    Whole,
    Wipe,
    Peek,
    Blinds,
    Checkerboard,
    RandomBars,
    Dissolve,
    Strips,
    Split,
    Box,
    Circle,
    Diamond,
    Plus,
    Wedge,
    Wheel,
}

public readonly record struct MotionFrame(double Opacity, double OffsetX, double OffsetY, double Scale, double Rotation, double Reveal)
{
    public static readonly MotionFrame Rest = new(1, 0, 0, 1, 0, 1);

    public RevealShape Shape { get; init; }

    public string? Direction { get; init; }

    public double OwnShiftX { get; init; }

    public double OwnShiftY { get; init; }
}

public interface IPresetMotion
{
    bool Matches(AnimationCategory category, string preset);

    MotionFrame Entering(double eased, double progress, string preset, string? direction);
}

public interface IAnimationMotions
{
    MotionFrame At(AnimationCategory category, string preset, double progress, string? direction = null);

    MotionFrame Resting(AnimationCategory category, string preset);

    bool Knows(AnimationCategory category, string preset);
}

public sealed class AnimationMotions(IReadOnlyList<IPresetMotion> motions, IPresetMotion fallback) : IAnimationMotions
{
    public AnimationMotions() : this(
    [
        new StepMotion("appear", "disappear", "flash-once"),
        new FlyMotion(),
        new FloatMotion(),
        new ZoomMotion(),
        new RevealMotion(),
        new PeekMotion(),
        new SpinMotion(),
        new GrowMotion(),
        new TeeterMotion(),
        new BounceMotion(),
        new PulseMotion(),
        new PathMotion(),
        new FadeMotion("fade", "random"),
    ], new FadeMotion())
    {
    }

    public MotionFrame At(AnimationCategory category, string preset, double progress, string? direction = null)
    {
        var t = Math.Clamp(progress, 0, 1);
        var eased = t * t * (3 - 2 * t);
        var name = preset ?? string.Empty;
        var motion = motions.FirstOrDefault(candidate => candidate.Matches(category, name)) ?? fallback;
        return category == AnimationCategory.Exit ? motion.Entering(1 - eased, 1 - t, name, direction) : motion.Entering(eased, t, name, direction);
    }

    public MotionFrame Resting(AnimationCategory category, string preset) => category switch
    {
        AnimationCategory.MotionPath => MotionFrame.Rest,
        AnimationCategory.Exit => At(category, preset, 0),
        _ => At(category, preset, 1),
    };

    public bool Knows(AnimationCategory category, string preset) => motions.Any(candidate => candidate.Matches(category, preset ?? string.Empty));
}

public sealed class FadeMotion(params string[] presets) : IPresetMotion
{
    public bool Matches(AnimationCategory category, string preset) =>
        category is AnimationCategory.Entrance or AnimationCategory.Exit && (presets.Length == 0 || presets.Contains(preset, StringComparer.Ordinal));

    public MotionFrame Entering(double eased, double progress, string preset, string? direction) => MotionFrame.Rest with { Opacity = eased };
}

public sealed class StepMotion(params string[] presets) : IPresetMotion
{
    public bool Matches(AnimationCategory category, string preset) => presets.Contains(preset, StringComparer.Ordinal);

    public MotionFrame Entering(double eased, double progress, string preset, string? direction) => MotionFrame.Rest with { Opacity = progress >= 0.5 ? 1 : 0 };
}

public sealed class FlyMotion : IPresetMotion
{
    public bool Matches(AnimationCategory category, string preset) =>
        category is AnimationCategory.Entrance or AnimationCategory.Exit
        && (preset.StartsWith("fly", StringComparison.Ordinal) || preset.StartsWith("crawl", StringComparison.Ordinal));

    public MotionFrame Entering(double eased, double progress, string preset, string? direction)
    {
        var (x, y) = new MotionDirections().Vector(direction ?? Implied(preset));
        return MotionFrame.Rest with { OffsetX = (1 - eased) * x, OffsetY = (1 - eased) * y };
    }

    private string Implied(string preset) =>
        preset.EndsWith("-left", StringComparison.Ordinal) ? "from-left"
        : preset.EndsWith("-right", StringComparison.Ordinal) ? "from-right"
        : preset.EndsWith("-top", StringComparison.Ordinal) ? "from-top"
        : "from-bottom";
}

public sealed class FloatMotion : IPresetMotion
{
    public bool Matches(AnimationCategory category, string preset) => preset is "float";

    public MotionFrame Entering(double eased, double progress, string preset, string? direction) =>
        MotionFrame.Rest with { Opacity = eased, OffsetY = (1 - eased) * 0.15 };
}

public sealed class ZoomMotion : IPresetMotion
{
    public bool Matches(AnimationCategory category, string preset) => preset is "zoom" or "stretchy" or "grow-and-turn" or "spiral-in" or "swivel";

    public MotionFrame Entering(double eased, double progress, string preset, string? direction) => preset switch
    {
        "grow-and-turn" => MotionFrame.Rest with { Opacity = eased, Scale = 0.2 + 0.8 * eased, Rotation = 90 * (1 - eased) },
        "spiral-in" => MotionFrame.Rest with { Opacity = eased, Scale = 0.1 + 0.9 * eased, Rotation = 720 * (1 - eased), OffsetX = (1 - eased) * 0.5, OffsetY = -(1 - eased) * 0.5 },
        "swivel" => MotionFrame.Rest with { Opacity = eased, Scale = Math.Max(0.05, Math.Abs(Math.Cos((1 - eased) * Math.PI * 2))) },
        _ => MotionFrame.Rest with { Opacity = eased, Scale = 0.2 + 0.8 * eased },
    };
}

public sealed class RevealMotion : IPresetMotion
{
    private readonly Dictionary<string, (RevealShape Shape, string Direction)> _shapes = new(StringComparer.Ordinal)
    {
        ["wipe"] = (RevealShape.Wipe, "from-bottom"),
        ["blinds"] = (RevealShape.Blinds, "horizontal"),
        ["strips"] = (RevealShape.Strips, "right-to-bottom"),
        ["random-bars"] = (RevealShape.RandomBars, "horizontal"),
        ["checkerboard"] = (RevealShape.Checkerboard, "across"),
        ["dissolve-in"] = (RevealShape.Dissolve, string.Empty),
        ["dissolve-out"] = (RevealShape.Dissolve, string.Empty),
        ["split"] = (RevealShape.Split, "horizontal-in"),
        ["box"] = (RevealShape.Box, "in"),
        ["circle"] = (RevealShape.Circle, "in"),
        ["diamond"] = (RevealShape.Diamond, "in"),
        ["plus"] = (RevealShape.Plus, "in"),
        ["wedge"] = (RevealShape.Wedge, string.Empty),
        ["wheel"] = (RevealShape.Wheel, string.Empty),
    };

    public bool Matches(AnimationCategory category, string preset) =>
        category is AnimationCategory.Entrance or AnimationCategory.Exit && _shapes.ContainsKey(preset);

    public MotionFrame Entering(double eased, double progress, string preset, string? direction)
    {
        var (shape, standard) = _shapes[preset];
        return MotionFrame.Rest with { Reveal = eased, Shape = shape, Direction = string.IsNullOrEmpty(direction) ? standard : direction };
    }
}

public sealed class PeekMotion : IPresetMotion
{
    public bool Matches(AnimationCategory category, string preset) => preset is "peek-in" or "peek-out";

    public MotionFrame Entering(double eased, double progress, string preset, string? direction)
    {
        var (x, y) = new MotionDirections().Vector(direction ?? "from-bottom");
        return MotionFrame.Rest with { Shape = RevealShape.Peek, OwnShiftX = (1 - eased) * x, OwnShiftY = (1 - eased) * y };
    }
}

public sealed class SpinMotion : IPresetMotion
{
    public bool Matches(AnimationCategory category, string preset) => preset is "spin";

    public MotionFrame Entering(double eased, double progress, string preset, string? direction) => MotionFrame.Rest with { Rotation = 360 * eased };
}

public sealed class GrowMotion : IPresetMotion
{
    public bool Matches(AnimationCategory category, string preset) => preset is "grow";

    public MotionFrame Entering(double eased, double progress, string preset, string? direction) => MotionFrame.Rest with { Scale = 1 + 0.35 * Math.Sin(progress * Math.PI) };
}

public sealed class TeeterMotion : IPresetMotion
{
    public bool Matches(AnimationCategory category, string preset) => preset is "teeter" or "wave";

    public MotionFrame Entering(double eased, double progress, string preset, string? direction) =>
        MotionFrame.Rest with { Rotation = 12 * Math.Sin(progress * Math.PI * 4) * (1 - progress) };
}

public sealed class BounceMotion : IPresetMotion
{
    public bool Matches(AnimationCategory category, string preset) => preset is "bounce";

    public MotionFrame Entering(double eased, double progress, string preset, string? direction) =>
        MotionFrame.Rest with { Opacity = Math.Min(1, progress * 3), OffsetY = -0.6 * Math.Abs(Math.Cos(progress * Math.PI * 2.5)) * (1 - progress) };
}

public sealed class PulseMotion : IPresetMotion
{
    public bool Matches(AnimationCategory category, string preset) => preset is "pulse" or "flash" or "blink" or "bold-flash" or "transparency" or "color";

    public MotionFrame Entering(double eased, double progress, string preset, string? direction) =>
        MotionFrame.Rest with { Opacity = 1 - 0.7 * Math.Abs(Math.Sin(progress * Math.PI * 2)) };
}

public sealed class PathMotion : IPresetMotion
{
    public bool Matches(AnimationCategory category, string preset) => category == AnimationCategory.MotionPath;

    public MotionFrame Entering(double eased, double progress, string preset, string? direction) =>
        MotionFrame.Rest with { OffsetX = -0.5 + eased, OffsetY = -0.35 * Math.Sin(eased * Math.PI) };
}

public sealed class MotionDirections
{
    public (double X, double Y) Vector(string direction)
    {
        var x = direction.Contains("left", StringComparison.Ordinal) ? -1.0 : direction.Contains("right", StringComparison.Ordinal) ? 1.0 : 0.0;
        var y = direction.Contains("top", StringComparison.Ordinal) ? -1.0 : direction.Contains("bottom", StringComparison.Ordinal) ? 1.0 : 0.0;
        return x == 0 && y == 0 ? (0, 1) : (x, y);
    }
}
