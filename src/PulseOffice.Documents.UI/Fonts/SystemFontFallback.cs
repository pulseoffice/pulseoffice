using System.Collections.Concurrent;
using System.Globalization;
using Avalonia.Media;
using PulseOffice.Documents.Layout.Measurement;

namespace PulseOffice.Documents.UI.Fonts;

public sealed class SystemFontFallback : IFontFallback
{
    private readonly ConcurrentDictionary<(int CodePoint, string Family, bool Bold, bool Italic), string?> _matches = new();

    public string? FamilyFor(int codePoint, FontKey font) =>
        _matches.GetOrAdd((codePoint, font.Family.ToLowerInvariant(), font.Bold, font.Italic), key => Match(key.CodePoint, font));

    private string? Match(int codePoint, FontKey font) =>
        FontManager.Current.TryMatchCharacter(codePoint, font.Italic ? FontStyle.Italic : FontStyle.Normal, font.Bold ? FontWeight.Bold : FontWeight.Normal,
            FontStretch.Normal, new FontFamily(font.Family), CultureInfo.CurrentUICulture, out var typeface)
            && !string.Equals(typeface.FontFamily.Name, font.Family, StringComparison.OrdinalIgnoreCase)
            ? typeface.FontFamily.Name
            : null;
}
