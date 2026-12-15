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

    private readonly string[] _colorEmoji = ["Noto Color Emoji", "Segoe UI Emoji", "Apple Color Emoji", "Twemoji Mozilla"];

    private string? Match(int codePoint, FontKey font)
    {
        if (codePoint is >= 0x1F000 and <= 0x1FAFF)
        {
            foreach (var family in _colorEmoji)
                if (Matched(codePoint, font, family) is { } emoji && string.Equals(emoji, family, StringComparison.OrdinalIgnoreCase))
                    return emoji;
        }
        return Matched(codePoint, font, font.Family) is { } name && !string.Equals(name, font.Family, StringComparison.OrdinalIgnoreCase) ? name : null;
    }

    private string? Matched(int codePoint, FontKey font, string family) =>
        FontManager.Current.TryMatchCharacter(codePoint, font.Italic ? FontStyle.Italic : FontStyle.Normal, font.Bold ? FontWeight.Bold : FontWeight.Normal,
            FontStretch.Normal, new FontFamily(family), CultureInfo.CurrentUICulture, out var typeface)
            ? typeface.FontFamily.Name
            : null;
}
