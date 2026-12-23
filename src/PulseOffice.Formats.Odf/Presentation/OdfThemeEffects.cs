using System.Globalization;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Foundation.Units;
using PulseOffice.Presentations;

namespace PulseOffice.Formats.Odf;

internal sealed class OdfThemeEffects
{
    public string Write(ThemeEffect effect)
    {
        var parts = new List<string>();
        if (effect.Shadow.Enabled)
            parts.Add(Join("shadow", effect.Shadow.ColorHex, Number(effect.Shadow.Opacity), Number(effect.Shadow.Blur.Value), Number(effect.Shadow.OffsetX.Value), Number(effect.Shadow.OffsetY.Value)));
        if (effect.Glow.Enabled)
            parts.Add(Join("glow", effect.Glow.ColorHex, Number(effect.Glow.Opacity), Number(effect.Glow.Radius.Value)));
        if (effect.SoftEdge.Value > 0) parts.Add(Join("soft-edge", Number(effect.SoftEdge.Value)));
        return string.Join(';', parts);
    }

    public ThemeEffect Read(string text)
    {
        var effect = new ThemeEffect();
        foreach (var part in text.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var fields = part.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            effect = fields switch
            {
                ["shadow", var colour, var opacity, var blur, var x, var y] when Hex(colour) && Real(opacity) is { } o && Whole(blur) is { } b && Whole(x) is { } dx && Whole(y) is { } dy =>
                    effect with { Shadow = ShapeShadow.Default with { Enabled = true, ColorHex = colour, Opacity = Math.Clamp(o, 0, 1), Blur = new Twip(b), OffsetX = new Twip(dx), OffsetY = new Twip(dy) } },
                ["glow", var colour, var opacity, var radius] when Hex(colour) && Real(opacity) is { } o && Whole(radius) is { } r =>
                    effect with { Glow = ShapeGlow.Default with { Enabled = true, ColorHex = colour, Opacity = Math.Clamp(o, 0, 1), Radius = new Twip(r) } },
                ["soft-edge", var radius] when Whole(radius) is { } r and > 0 => effect with { SoftEdge = new Twip(r) },
                _ => effect,
            };
        }
        return effect;
    }

    private string Join(params string[] fields) => string.Join(' ', fields);

    private string Number(double value) => value.ToString("0.####", CultureInfo.InvariantCulture);

    private bool Hex(string text) => text.Length == 7 && text[0] == '#' && text.Skip(1).All(Uri.IsHexDigit);

    private double? Real(string text) => double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) && double.IsFinite(value) ? value : null;

    private int? Whole(string text) => int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : null;
}
