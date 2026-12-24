using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using A = DocumentFormat.OpenXml.Drawing;

namespace PulseOffice.Formats.OpenXml;

internal sealed class DrawingThemeFonts
{
    public string? Resolve(string? typeface, OpenXmlElement anchor, OpenXmlElement? reference)
    {
        if (typeface is { Length: > 0 } && !typeface.StartsWith('+')) return typeface;
        var major = typeface is "+mj-lt" || typeface is null && reference?.GetAttributes().FirstOrDefault(attribute => attribute.LocalName == "idx").Value == "major";
        if (Scheme(anchor) is not { } scheme) return null;
        var font = major ? scheme.MajorFont?.LatinFont : scheme.MinorFont?.LatinFont;
        return font?.Typeface?.Value is { Length: > 0 } value ? value : null;
    }

    private A.FontScheme? Scheme(OpenXmlElement anchor) =>
        anchor.Ancestors<OpenXmlPartRootElement>().FirstOrDefault()?.OpenXmlPart switch
        {
            SlidePart slide => slide.SlideLayoutPart?.SlideMasterPart?.ThemePart?.Theme?.ThemeElements?.FontScheme,
            SlideLayoutPart layout => layout.SlideMasterPart?.ThemePart?.Theme?.ThemeElements?.FontScheme,
            SlideMasterPart master => master.ThemePart?.Theme?.ThemeElements?.FontScheme,
            DrawingsPart drawings => drawings.GetParentParts().OfType<WorksheetPart>().FirstOrDefault()?.GetParentParts().OfType<WorkbookPart>().FirstOrDefault()?.ThemePart?.Theme?.ThemeElements?.FontScheme,
            _ => null,
        };
}
