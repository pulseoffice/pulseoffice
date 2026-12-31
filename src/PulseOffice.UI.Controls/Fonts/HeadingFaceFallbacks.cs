using Avalonia.Media;
using Avalonia.Media.Fonts;

namespace PulseOffice.UI.Controls.Fonts;

public sealed class HeadingFaceFallbacks(InterfaceFontFallbacks fallbacks) : IInterfaceFontFallbacks
{
    public void Use(string language)
    {
        fallbacks.Use(language);
        foreach (var fallback in fallbacks) GiveHeadingsTheRealBold(fallback.FontFamily);
    }

    private void GiveHeadingsTheRealBold(FontFamily family)
    {
        var fonts = FontManager.Current;
        if (fonts.SystemFonts is not FontCollectionBase system
            || !system.TryGetFamilyTypefaces(family.Name, out var faces)
            || faces.Any(face => face is { Weight: FontWeight.SemiBold, Style: FontStyle.Normal })
            || !faces.Any(face => face is { Weight: FontWeight.Bold, Style: FontStyle.Normal })
            || !fonts.TryGetGlyphTypeface(new Typeface(family, FontStyle.Normal, FontWeight.Bold), out var bold)) return;
        system.TryAddGlyphTypeface(bold, new FontCollectionKey(FontStyle.Normal, FontWeight.SemiBold, FontStretch.Normal));
    }
}
