using Avalonia.Media;

namespace PulseOffice.UI.Theming;

public readonly record struct HeaderTones(Color Strong, Color Companion, Color Soft, Color Line, Color Ink);

public interface IHeaderPalette
{
    HeaderTones For(Color brand, PaletteVariant variant);
}

public sealed class ReadableHeaderPalette(IColorContrast contrast, IAccentPalette accents) : IHeaderPalette
{
    private const double OpacityStep = 0.01;

    private const double FirstNeutralLikeHue = 205;

    private const double LastNeutralLikeHue = 235;

    public HeaderTones For(Color brand, PaletteVariant variant)
    {
        var colors = Palette.Colors(variant);
        var surface = colors[Palette.Keys.Surface];
        var secondary = colors[Palette.Keys.TextSecondary];
        if (variant == PaletteVariant.HighContrast) return new HeaderTones(surface, surface, surface, Colors.Transparent, secondary);

        var light = variant == PaletteVariant.Light;
        var accent = accents.For(brand, variant).Text;
        var line = light ? brand : accent;
        var primary = colors[Palette.Keys.TextPrimary];
        if (BlendsWithNeutrals(brand))
        {
            var wash = light ? DesignTokens.HeaderBlueOpacity : DesignTokens.HeaderBlueOpacityOnDark;
            var blue = Tint(surface, brand, wash, [primary]);
            var sky = Tint(surface, Turned(brand, -DesignTokens.HeaderHueShift), wash, [primary]);
            var pale = Tint(surface, brand, light ? DesignTokens.HeaderSoftOpacity : DesignTokens.HeaderSoftOpacityOnDark, [primary]);
            return new HeaderTones(blue, sky, pale, line, contrast.Readable(secondary, [blue, sky, pale], ReadableAccentPalette.TextContrast));
        }

        Color[] inks = [primary, secondary, accent];
        var strength = light ? DesignTokens.HeaderStrongOpacity : DesignTokens.HeaderStrongOpacityOnDark;
        return new HeaderTones(
            Tint(surface, brand, strength, inks),
            Tint(surface, Turned(brand, DesignTokens.HeaderHueShift), strength, inks),
            Tint(surface, brand, light ? DesignTokens.HeaderSoftOpacity : DesignTokens.HeaderSoftOpacityOnDark, inks),
            line,
            secondary);
    }

    private bool BlendsWithNeutrals(Color brand) => brand.ToHsv().H is >= FirstNeutralLikeHue and <= LastNeutralLikeHue;

    private Color Turned(Color brand, double degrees)
    {
        var hsv = brand.ToHsv();
        return HsvColor.ToRgb((hsv.H + degrees + 360) % 360, hsv.S, hsv.V);
    }

    private Color Tint(Color surface, Color brand, double opacity, IReadOnlyCollection<Color> inks)
    {
        var tint = contrast.Over(surface, brand, opacity);
        while (opacity > OpacityStep && inks.Any(ink => contrast.Ratio(ink, tint) < ReadableAccentPalette.TextContrast))
        {
            opacity -= OpacityStep;
            tint = contrast.Over(surface, brand, opacity);
        }

        return tint;
    }
}
