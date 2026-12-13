using System.Collections.Concurrent;
using Avalonia.Media;

namespace PulseOffice.UI.Controls.Fonts;

public interface IFontFaceOrder
{
    void Settle(string family);
}

public sealed class RegularFaceFirst : IFontFaceOrder
{
    private static readonly (FontStyle Style, FontWeight Weight)[] Variants =
    [
        (FontStyle.Italic, FontWeight.Normal),
        (FontStyle.Normal, FontWeight.Bold),
        (FontStyle.Italic, FontWeight.Bold),
    ];

    private readonly ConcurrentDictionary<string, bool> _settled = new(StringComparer.OrdinalIgnoreCase);
    private readonly Lock _lock = new();

    public void Settle(string family)
    {
        if (string.IsNullOrEmpty(family) || family.StartsWith('$') || _settled.TryGetValue(family, out var done) && done) return;
        lock (_lock)
        {
            if (!_settled.TryAdd(family, false)) return;
            try
            {
                Load(family);
            }
            finally
            {
                _settled[family] = true;
            }
        }
    }

    private void Load(string family)
    {
        var fonts = FontManager.Current;
        var requested = new FontFamily(family);
        if (!fonts.TryGetGlyphTypeface(new Typeface(requested), out var regular)) return;
        if (!fonts.SystemFonts.TryGetFamilyTypefaces(regular.FamilyName, out var available)) return;
        foreach (var (style, weight) in Variants)
        {
            if (available.Any(face => face.Style == style && face.Weight == weight))
                fonts.TryGetGlyphTypeface(new Typeface(requested, style, weight), out _);
        }
    }
}
