namespace PulseOffice.Presentations;

public interface IMotionPathShapes
{
    string? PathOf(string preset);
}

public sealed class MotionPathShapes : IMotionPathShapes
{
    private readonly IReadOnlyDictionary<string, string> _paths = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["line"] = "M 0 0 L 0 0.25 E",
        ["curve"] = "M 0 0 C 0.26667 0.08333 0.26667 0.16667 0 0.25 E",
        ["left"] = "M 0 0 L -0.25 0 E",
        ["right"] = "M 0 0 L 0.25 0 E",
        ["up"] = "M 0 0 L 0 -0.25 E",
        ["diagonal-down-right"] = "M 0 0 L 0.2 0.2 E",
        ["arc-down"] = "M 0 0 C 0.03 0.12 0.22 0.12 0.25 0 E",
        ["arc-up"] = "M 0 0 C 0.03 -0.12 0.22 -0.12 0.25 0 E",
        ["turn-down"] = "M 0 0 C 0.12 0 0.18 0.06 0.18 0.2 E",
        ["path-wave"] = "M 0 0 C 0.04 -0.08 0.08 -0.08 0.1 0 C 0.12 0.08 0.16 0.08 0.2 0 C 0.24 -0.08 0.28 -0.08 0.3 0 E",
        ["zigzag"] = "M 0 0 L 0.05 0.06 L 0.1 0 L 0.15 0.06 L 0.2 0 L 0.25 0.06 E",
        ["path-circle"] = "M 0 0 C 0.055 0 0.1 0.045 0.1 0.1 C 0.1 0.155 0.055 0.2 0 0.2 C -0.055 0.2 -0.1 0.155 -0.1 0.1 C -0.1 0.045 -0.055 0 0 0 E",
        ["path-square"] = "M 0 0 L 0.1 0 L 0.1 0.18 L -0.1 0.18 L -0.1 0 L 0 0 E",
        ["path-diamond"] = "M 0 0 L 0.1 0.1 L 0 0.2 L -0.1 0.1 L 0 0 E",
        ["path-triangle"] = "M 0 0 L 0.1 0.18 L -0.1 0.18 L 0 0 E",
        ["heart"] = "M 0 0.05 C 0 -0.03 0.1 -0.03 0.1 0.04 C 0.1 0.1 0.03 0.14 0 0.18 C -0.03 0.14 -0.1 0.1 -0.1 0.04 C -0.1 -0.03 0 -0.03 0 0.05 E",
        ["loop-de-loop"] = "M 0 0 C 0.08 0 0.14 -0.1 0.08 -0.12 C 0.02 -0.14 0.02 -0.02 0.1 0 C 0.16 0.01 0.22 0 0.25 0 E",
    };

    public string? PathOf(string preset) => _paths.GetValueOrDefault(preset);
}
