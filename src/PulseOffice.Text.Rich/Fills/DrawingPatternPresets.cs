using PulseOffice.Foundation.Units;

namespace PulseOffice.Drawing.Shapes;

public sealed record DrawingPatternPreset(string Token, HatchKind Kind, double AngleDegrees, double DistancePoints)
{
    public bool Matches(ShapeHatch hatch) =>
        hatch.Kind == Kind && Math.Abs(Folded(hatch.AngleDegrees) - Folded(AngleDegrees)) < 0.5
        && Math.Abs(hatch.Distance.ToPoints() - DistancePoints) < 0.25;

    public bool Points(ShapeHatch hatch) => hatch.Kind == Kind && Math.Abs(Folded(hatch.AngleDegrees) - Folded(AngleDegrees)) < 0.5;

    public ShapeHatch Apply(ShapeHatch hatch) => hatch with
    {
        Kind = Kind,
        AngleDegrees = AngleDegrees,
        Distance = Twip.FromPoints(DistancePoints),
        Preset = Token,
    };

    private static double Folded(double degrees) => ((degrees % 180) + 180) % 180;
}

public sealed class DrawingPatternPresets
{
    private readonly IReadOnlyList<DrawingPatternPreset> _presets =
    [
        new("upDiag", HatchKind.Single, 45, 4), new("ltUpDiag", HatchKind.Single, 45, 4.5), new("dkUpDiag", HatchKind.Single, 45, 2),
        new("wdUpDiag", HatchKind.Single, 45, 6), new("dashUpDiag", HatchKind.Single, 45, 5),
        new("dnDiag", HatchKind.Single, 135, 4), new("ltDnDiag", HatchKind.Single, 135, 4.5), new("dkDnDiag", HatchKind.Single, 135, 2),
        new("wdDnDiag", HatchKind.Single, 135, 6), new("dashDnDiag", HatchKind.Single, 135, 5),
        new("horz", HatchKind.Single, 0, 4), new("ltHorz", HatchKind.Single, 0, 4.5), new("dkHorz", HatchKind.Single, 0, 2),
        new("narHorz", HatchKind.Single, 0, 1.5), new("dashHorz", HatchKind.Single, 0, 5),
        new("vert", HatchKind.Single, 90, 4), new("ltVert", HatchKind.Single, 90, 4.5), new("dkVert", HatchKind.Single, 90, 2),
        new("narVert", HatchKind.Single, 90, 1.5), new("dashVert", HatchKind.Single, 90, 5),
        new("cross", HatchKind.Double, 0, 4), new("smGrid", HatchKind.Double, 0, 3), new("lgGrid", HatchKind.Double, 0, 6),
        new("dotGrid", HatchKind.Double, 0, 5), new("smCheck", HatchKind.Double, 0, 2), new("lgCheck", HatchKind.Double, 0, 4.5),
        new("plaid", HatchKind.Double, 0, 3.5), new("weave", HatchKind.Double, 45, 3.5), new("trellis", HatchKind.Double, 45, 2.5),
        new("diagCross", HatchKind.Double, 45, 4), new("openDmnd", HatchKind.Double, 45, 6), new("dotDmnd", HatchKind.Double, 45, 5),
        new("solidDmnd", HatchKind.Double, 45, 4.5), new("diagBrick", HatchKind.Single, 45, 3.5), new("horzBrick", HatchKind.Double, 0, 5.5),
        new("shingle", HatchKind.Single, 45, 5.5), new("divot", HatchKind.Single, 0, 5.5), new("wave", HatchKind.Single, 0, 3.5),
        new("zigZag", HatchKind.Single, 0, 2.5), new("sphere", HatchKind.Double, 0, 5),
        new("smConfetti", HatchKind.Triple, 0, 3), new("lgConfetti", HatchKind.Triple, 0, 5),
        new("pct5", HatchKind.Triple, 45, 6), new("pct10", HatchKind.Triple, 45, 5), new("pct20", HatchKind.Triple, 45, 4),
        new("pct25", HatchKind.Triple, 45, 3.5), new("pct30", HatchKind.Triple, 45, 3), new("pct40", HatchKind.Triple, 45, 2.5),
        new("pct50", HatchKind.Triple, 45, 2), new("pct60", HatchKind.Triple, 45, 1.75), new("pct70", HatchKind.Triple, 45, 1.5),
        new("pct75", HatchKind.Triple, 45, 1.25), new("pct80", HatchKind.Triple, 45, 1), new("pct90", HatchKind.Triple, 45, 0.75),
    ];

    public IReadOnlyList<DrawingPatternPreset> All => _presets;

    public DrawingPatternPreset? Kept(ShapeHatch hatch)
    {
        ArgumentNullException.ThrowIfNull(hatch);
        return hatch.Preset is { } chosen && _presets.FirstOrDefault(preset => preset.Token == chosen) is { } kept && kept.Matches(hatch) ? kept : null;
    }

    public ShapeHatch Read(string? token, ShapeHatch hatch) =>
        _presets.FirstOrDefault(preset => preset.Token == token) is { } found ? found.Apply(hatch) : _presets[1].Apply(hatch);

    public string Token(ShapeHatch hatch)
    {
        ArgumentNullException.ThrowIfNull(hatch);
        if (Kept(hatch) is { } kept) return kept.Token;
        return (_presets.FirstOrDefault(preset => preset.Matches(hatch))
            ?? _presets.Where(preset => preset.Points(hatch)).MinBy(preset => Math.Abs(preset.DistancePoints - hatch.Distance.ToPoints()))
            ?? _presets.Where(preset => preset.Kind == hatch.Kind).MinBy(preset => Math.Abs(preset.DistancePoints - hatch.Distance.ToPoints()))!).Token;
    }

    public bool Loses(ShapeHatch hatch)
    {
        ArgumentNullException.ThrowIfNull(hatch);
        var token = Token(hatch);
        return !_presets.First(preset => preset.Token == token).Matches(hatch);
    }
}
