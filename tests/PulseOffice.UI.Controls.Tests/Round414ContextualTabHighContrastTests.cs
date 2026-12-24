using Avalonia.Styling;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Ribbon;
using PulseOffice.UI.Theming;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class Round414ContextualTabHighContrastTests
{
    private readonly WcagColorContrast _contrast = new();

    [Fact]
    public void High_contrast_contextual_tab_labels_reach_seven_to_one_on_every_tinted_surface()
    {
        var looks = new ContextualTabLooks(_contrast);
        var tab = new RibbonTab("Object", []) { IsContextual = true, AccentHex = "#DC2626" };

        var look = looks.For(tab, selected: true, hovered: false, PaletteVariant.HighContrast)!;

        var colors = Palette.Colors(PaletteVariant.HighContrast);
        foreach (var key in Palette.Backgrounds)
            Assert.True(_contrast.Ratio(look.Text, _contrast.Over(colors[key], look.Band, look.Tint.A / 255.0)) >= 6.9, key);
    }

    [Fact]
    public void The_high_contrast_theme_is_recognised_through_its_own_key_and_not_taken_for_light()
    {
        var looks = new ContextualTabLooks(_contrast);

        Assert.Equal(PaletteVariant.HighContrast, looks.VariantOf(new ThemeVariant("HighContrast", ThemeVariant.Dark)));
        Assert.Equal(PaletteVariant.Dark, looks.VariantOf(ThemeVariant.Dark));
        Assert.Equal(PaletteVariant.Light, looks.VariantOf(ThemeVariant.Light));
    }
}
