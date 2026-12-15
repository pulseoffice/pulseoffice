using PulseOffice.Typography.OpenType.Metrics;

namespace PulseOffice.Documents.Layout.Measurement;

public sealed class IgnorableCharacters
{
    public bool Contains(char character) => character switch
    {
        '­' or '͏' or '؜' or '᠎' or '﻿' => true,
        >= '​' and <= '‏' => true,
        >= '‪' and <= '‮' => true,
        >= '⁠' and <= '⁯' => true,
        >= '︀' and <= '️' => true,
        _ => false,
    };
}

public interface IGlyphCoverage
{
    bool[] Missing(FontKey font, string text);
}

public sealed class FullGlyphCoverage : IGlyphCoverage
{
    public bool[] Missing(FontKey font, string text) => new bool[text.Length];
}

public sealed class FontFileGlyphCoverage(IFontFileLocator locator) : IGlyphCoverage
{
    private readonly IgnorableCharacters _ignorable = new();

    public bool[] Missing(FontKey font, string text)
    {
        var missing = new bool[text.Length];
        if (locator.Find(font.Family, font.Bold, font.Italic) is not { } file) return missing;
        for (var i = 0; i < text.Length; i++)
        {
            var character = text[i];
            if (char.IsLowSurrogate(character) || char.IsWhiteSpace(character) || char.IsControl(character) || _ignorable.Contains(character)) continue;
            var codePoint = char.IsHighSurrogate(character) && i + 1 < text.Length ? char.ConvertToUtf32(character, text[i + 1]) : character;
            missing[i] = file.GlyphOf(codePoint) == 0;
        }
        return missing;
    }
}

public interface IFontFallback
{
    string? FamilyFor(int codePoint, FontKey font);
}

public sealed class NoFontFallback : IFontFallback
{
    public string? FamilyFor(int codePoint, FontKey font) => null;
}
