using Avalonia.Media;
using PulseOffice.Foundation.Modules;
using PulseOffice.UI.Theming;
using Xunit;

namespace PulseOffice.UI.Tests;

public sealed class HeaderPaletteTests
{
    private readonly WcagColorContrast _contrast = new();

    [Theory]
    [InlineData(PaletteVariant.Light)]
    [InlineData(PaletteVariant.Dark)]
    public void Header_text_stays_readable_on_every_module_tint(PaletteVariant variant)
    {
        var accents = new ReadableAccentPalette(_contrast);
        var colors = Palette.Colors(variant);
        foreach (var brand in ModuleIdentity.All.Select(module => module.AccentHex).Append(DesignTokens.ShellAccent).Select(Color.Parse))
        {
            var tones = new ReadableHeaderPalette(_contrast, accents).For(brand, variant);
            Assert.NotEqual(tones.Soft, tones.Strong);
            foreach (var tint in new[] { tones.Soft, tones.Strong, tones.Companion })
                foreach (var ink in new[] { colors[Palette.Keys.TextPrimary], tones.Ink })
                    Assert.True(_contrast.Ratio(ink, tint) >= ReadableAccentPalette.TextContrast, $"{ink} on {tint}");
        }
    }

    [Fact]
    public void High_contrast_keeps_a_plain_header()
    {
        var tones = new ReadableHeaderPalette(_contrast, new ReadableAccentPalette(_contrast)).For(Color.Parse(DesignTokens.ShellAccent), PaletteVariant.HighContrast);
        Assert.Equal(tones.Soft, tones.Strong);
        Assert.Equal(0, tones.Line.A);
    }
}
