using Avalonia;
using Avalonia.Platform;
using PulseOffice.Testing;
using PulseOffice.UI.Theming;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class SystemHighContrastTests(HeadlessDesktopSession headless)
{
    private sealed class FakeSystemColors : ISystemColors
    {
        public PlatformColorValues? Current { get; set; } = new() { ThemeVariant = PlatformThemeVariant.Light };

        public event EventHandler<PlatformColorValues>? Changed;

        public void Switch(PlatformColorValues values)
        {
            Current = values;
            Changed?.Invoke(this, values);
        }
    }

    [Fact]
    public Task The_system_theme_follows_the_high_contrast_setting() => headless.Session.Dispatch(() =>
    {
        var application = Application.Current!;
        var before = application.RequestedThemeVariant;
        var system = new FakeSystemColors();
        using var theme = new ThemeService(application, system);
        try
        {
            theme.Apply(ThemePreference.System);
            Assert.Equal(PaletteVariant.Light, theme.Variant);

            system.Switch(new PlatformColorValues { ThemeVariant = PlatformThemeVariant.Dark, ContrastPreference = ColorContrastPreference.High });
            Assert.Equal(PaletteVariant.HighContrast, theme.Variant);

            theme.Apply(ThemePreference.Light);
            system.Switch(new PlatformColorValues { ThemeVariant = PlatformThemeVariant.Dark, ContrastPreference = ColorContrastPreference.NoPreference });
            Assert.Equal(PaletteVariant.Light, theme.Variant);
        }
        finally
        {
            application.RequestedThemeVariant = before;
        }
    }, CancellationToken.None);
}
