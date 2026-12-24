using Avalonia.Media;
using PulseOffice.Drawing.Shapes;

namespace PulseOffice.UI.Controls.Shapes;

public enum ShapePart
{
    Whole,
    EffectsBehind,
    EffectsOver,
    Text,
}

public readonly record struct ShapeSurroundings(string Hex)
{
    public ShapeSurroundings() : this(ShapeTextInk.PaperHex) { }

    public ShapeSurroundings(Color colour) : this($"#{colour.R:X2}{colour.G:X2}{colour.B:X2}") { }

    public ShapeSurroundings(uint argb) : this(Color.FromUInt32(argb)) { }

    public string? Language { get; init; }

    public IReadOnlyList<uint>? Accents { get; init; }

    public PulseOffice.Text.Rich.TextFields? Fields { get; init; }

    public double PixelsPerPoint { get; init; }

    public ShapePart Part { get; init; }

    public bool Paints(ShapePart part) => Part is ShapePart.Whole || Part == part;

    public PulseOffice.UI.Controls.Text.Rich.IPaintedTextLines? Painted { get; init; }
}
