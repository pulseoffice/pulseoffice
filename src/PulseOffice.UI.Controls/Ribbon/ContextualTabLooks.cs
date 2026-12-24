using Avalonia.Media;
using Avalonia.Styling;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Ribbon;

public sealed record ContextualTabLook(Color Band, Color Tint, Color Text);

public interface IContextualTabLooks
{
    ContextualTabLook? For(RibbonTab item, bool selected, bool hovered, PaletteVariant variant);

    PaletteVariant VariantOf(ThemeVariant? theme);
}

public sealed class ContextualTabLooks(IColorContrast contrast) : IContextualTabLooks
{
    private readonly ThemeVariant _highContrast = new("HighContrast", ThemeVariant.Dark);

    public ContextualTabLook? For(RibbonTab item, bool selected, bool hovered, PaletteVariant variant)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (item is not { IsContextual: true, AccentHex: { } hex } || !Color.TryParse(hex, out var accent)) return null;
        var strength = (variant == PaletteVariant.Light ? 0.10 : 0.20) + (hovered && !selected ? 0.10 : 0);
        var tint = new Color((byte)Math.Round(255 * strength), accent.R, accent.G, accent.B);
        var colors = Palette.Colors(variant);
        var backgrounds = Palette.Backgrounds.Select(key => contrast.Over(colors[key], accent, strength)).ToList();
        var level = variant == PaletteVariant.HighContrast ? ReadableAccentPalette.HighContrastText : ReadableAccentPalette.TextContrast;
        return new ContextualTabLook(accent, tint, contrast.Readable(accent, backgrounds, level));
    }

    public PaletteVariant VariantOf(ThemeVariant? theme) =>
        theme == _highContrast ? PaletteVariant.HighContrast
        : theme is not null && (theme == ThemeVariant.Dark || theme.InheritVariant == ThemeVariant.Dark) ? PaletteVariant.Dark
        : PaletteVariant.Light;
}
