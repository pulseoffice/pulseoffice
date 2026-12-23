using DocumentFormat.OpenXml.Packaging;
using PulseOffice.Presentations;
using D = DocumentFormat.OpenXml.Drawing;
using P = DocumentFormat.OpenXml.Presentation;

namespace PulseOffice.Formats.OpenXml;

internal sealed class OoxmlThemeEffects(XlsxShapeStyleMapper styles)
{
    public D.EffectList? Write(ThemeEffect effect) =>
        effect.IsEmpty ? null : styles.Effects(PulseOffice.Drawing.Shapes.ShapeStyle.Default with { Shadow = effect.Shadow, Glow = effect.Glow, SoftEdge = effect.SoftEdge });
}

internal sealed class OoxmlThemeEffectReader(DrawingShapeColourNormalizer normalizer, SchemeRoles schemes, XlsxShapeStyleMapper styles)
{
    public EffectScheme Read(ThemePart? part, ColorScheme colors)
    {
        var scheme = new EffectScheme();
        var list = part?.Theme?.ThemeElements?.FormatScheme?.EffectStyleList?.Elements<D.EffectStyle>().ToList() ?? [];
        using var scope = schemes.Enter(OoxmlColorMap.Standard, OoxmlColorMap.Standard, colors);
        for (var index = 0; index < Math.Min(3, list.Count); index++)
            if (list[index].GetFirstChild<D.EffectList>() is { } effects) scheme = scheme.With(index, Read(effects));
        return scheme;
    }

    private ThemeEffect Read(D.EffectList effects)
    {
        var clone = (D.EffectList)effects.CloneNode(true);
        foreach (var placeholder in clone.Descendants<D.SchemeColor>().Where(colour => colour.Val?.Value == D.SchemeColorValues.PhColor).ToList())
        {
            var black = new D.RgbColorModelHex { Val = "000000" };
            foreach (var modifier in placeholder.ChildElements.ToList()) black.AppendChild(modifier.CloneNode(true));
            placeholder.Parent!.ReplaceChild(black, placeholder);
        }
        var properties = new P.ShapeProperties(clone);
        normalizer.Normalize(new P.ShapeTree(new P.Shape(properties, new P.ShapeStyle())), null, () => null);
        var style = styles.Read(properties, null);
        return new ThemeEffect { Shadow = style.Shadow, Glow = style.Glow, SoftEdge = style.SoftEdge };
    }
}
