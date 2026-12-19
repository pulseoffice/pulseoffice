using PulseOffice.Drawing.Shapes;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace PulseOffice.Formats.OpenXml.Wordprocessing;

public sealed class DocxShadingFill(DocxValues values)
{
    private readonly IReadOnlyList<(HatchKind Kind, double Angle, W.ShadingPatternValues Pattern)> _hatches =
    [
        (HatchKind.Single, 0, W.ShadingPatternValues.HorizontalStripe),
        (HatchKind.Single, 90, W.ShadingPatternValues.VerticalStripe),
        (HatchKind.Single, 45, W.ShadingPatternValues.DiagonalStripe),
        (HatchKind.Single, 135, W.ShadingPatternValues.ReverseDiagonalStripe),
        (HatchKind.Double, 0, W.ShadingPatternValues.HorizontalCross),
        (HatchKind.Double, 45, W.ShadingPatternValues.DiagonalCross),
    ];

    public bool Expressible(ShapeFill fill) => fill switch
    {
        { IsVisible: false } => true,
        { Kind: ShapeFillKind.Solid, Opacity: >= 1 } => true,
        { Kind: ShapeFillKind.Hatch, Opacity: >= 1 } => Pattern(fill.Hatch) is not null,
        _ => false,
    };

    public W.Shading Write(ShapeFill fill)
    {
        if (!fill.IsVisible) return new W.Shading { Val = W.ShadingPatternValues.Clear, Color = "auto", Fill = "auto" };
        if (fill.Kind == ShapeFillKind.Hatch && Pattern(fill.Hatch) is { } pattern)
            return new W.Shading
            {
                Val = pattern,
                Color = values.Color(Opaque(fill.Hatch.ColorHex)),
                Fill = fill.Hatch.BackgroundHex is { } background ? values.Color(Opaque(background)) : "auto",
            };
        return new W.Shading { Val = W.ShadingPatternValues.Clear, Color = "auto", Fill = fill.RepresentativeArgb is { } argb ? values.Color(argb | 0xFF000000) : "auto" };
    }

    public ShapeFill? Read(W.Shading? shading)
    {
        if (shading is null) return null;
        var fill = values.Color(shading.Fill?.Value);
        var pattern = shading.Val?.Value;
        var hatch = _hatches.Where(row => pattern is { } known && row.Pattern == known).Select(row => ((HatchKind, double)?)(row.Kind, row.Angle)).FirstOrDefault();
        if (hatch is { } found && values.Color(shading.Color?.Value) is { } ink)
            return new ShapeFill
            {
                Kind = ShapeFillKind.Hatch,
                Hatch = new ShapeHatch { Kind = found.Item1, AngleDegrees = found.Item2, ColorHex = Hex(ink), BackgroundHex = fill is { } back ? Hex(back) : null },
            };
        return fill is { } argb ? ShapeFill.FromArgb(argb) : shading.Fill?.Value == "auto" ? ShapeFill.None : null;
    }

    private W.ShadingPatternValues? Pattern(ShapeHatch hatch)
    {
        var angle = ((hatch.AngleDegrees % 180) + 180) % 180;
        var folded = hatch.Kind == HatchKind.Double ? angle % 90 : angle;
        foreach (var row in _hatches)
            if (row.Kind == hatch.Kind && Math.Abs(row.Angle - folded) < 0.5) return row.Pattern;
        return null;
    }

    private uint Opaque(string hex) => ShapeFill.Default with { ColorHex = hex } is { SolidArgb: { } argb } ? argb : 0xFF000000;

    private string Hex(uint argb) => $"#{argb & 0xFFFFFF:X6}";
}
