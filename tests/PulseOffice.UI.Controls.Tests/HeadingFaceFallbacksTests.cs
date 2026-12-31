using Avalonia.Media;
using PulseOffice.UI.Controls.Fonts;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class HeadingFaceFallbacksTests
{
    [Theory]
    [InlineData("ja")]
    [InlineData("ko")]
    [InlineData("zh-Hans")]
    [InlineData("zh-Hant")]
    public Task Headings_use_the_bold_face_of_the_font_and_not_a_thickened_one(string language) => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var fallbacks = new InterfaceFontFallbacks();

        new HeadingFaceFallbacks(fallbacks).Use(language);

        foreach (var family in fallbacks.Select(fallback => fallback.FontFamily))
        {
            if (!FontManager.Current.SystemFonts.TryGetFamilyTypefaces(family.Name, out var faces) || faces.All(face => face.Weight != FontWeight.Bold)) continue;
            Assert.True(FontManager.Current.TryGetGlyphTypeface(new Typeface(family, FontStyle.Normal, FontWeight.SemiBold), out var heading));
            Assert.Equal(FontSimulations.None, heading.PlatformTypeface.FontSimulations);
        }
    }, CancellationToken.None);
}
