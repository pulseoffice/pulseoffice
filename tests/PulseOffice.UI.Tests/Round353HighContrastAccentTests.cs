using Avalonia.Media;
using PulseOffice.Foundation.Modules;
using PulseOffice.UI.Theming;
using Xunit;

namespace PulseOffice.UI.Tests;

public sealed class Round353HighContrastAccentTests
{
    private readonly WcagColorContrast _contrast = new();

    [Fact]
    public void High_contrast_accent_buttons_keep_white_text_at_seven_to_one()
    {
        var palette = new ReadableAccentPalette(_contrast);
        foreach (var kind in Enum.GetValues<ModuleKind>())
        {
            var hex = kind == ModuleKind.Shell ? DesignTokens.ShellAccent : ModuleIdentity.For(kind).AccentHex;
            var (fill, _) = palette.For(Color.Parse(hex), PaletteVariant.HighContrast);
            Assert.True(_contrast.Ratio(Colors.White, fill) >= ReadableAccentPalette.HighContrastText, $"{hex}: {_contrast.Ratio(Colors.White, fill):0.00}");
        }
    }
}
