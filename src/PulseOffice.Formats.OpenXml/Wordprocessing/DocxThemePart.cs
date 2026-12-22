using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using PulseOffice.Formats.OpenXml;
using D = DocumentFormat.OpenXml.Drawing;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace PulseOffice.Formats.OpenXml.Wordprocessing;

internal sealed class DocxThemePart(OoxmlFormatScheme formats)
{
    private const string ThemeName = "PulseOffice";

    public void Write(MainDocumentPart main)
    {
        var fonts = Fonts(main).ToList();
        if (fonts.Count == 0) return;
        var major = fonts.FirstOrDefault(font => font.Major).Face ?? fonts[0].Face;
        var minor = fonts.FirstOrDefault(font => !font.Major).Face ?? fonts[0].Face;
        var part = main.AddNewPart<ThemePart>();
        part.Theme = new D.Theme(
            new D.ThemeElements(
                new D.ColorScheme(
                    new D.Dark1Color(new D.SystemColor { Val = D.SystemColorValues.WindowText, LastColor = "000000" }),
                    new D.Light1Color(new D.SystemColor { Val = D.SystemColorValues.Window, LastColor = "FFFFFF" }),
                    new D.Dark2Color(Rgb("44546A")),
                    new D.Light2Color(Rgb("E7E6E6")),
                    new D.Accent1Color(Rgb("4472C4")),
                    new D.Accent2Color(Rgb("ED7D31")),
                    new D.Accent3Color(Rgb("A5A5A5")),
                    new D.Accent4Color(Rgb("FFC000")),
                    new D.Accent5Color(Rgb("5B9BD5")),
                    new D.Accent6Color(Rgb("70AD47")),
                    new D.Hyperlink(Rgb("0563C1")),
                    new D.FollowedHyperlinkColor(Rgb("954F72")))
                { Name = ThemeName },
                new D.FontScheme(
                    new D.MajorFont(new D.LatinFont { Typeface = major }, new D.EastAsianFont { Typeface = string.Empty }, new D.ComplexScriptFont { Typeface = string.Empty }),
                    new D.MinorFont(new D.LatinFont { Typeface = minor }, new D.EastAsianFont { Typeface = string.Empty }, new D.ComplexScriptFont { Typeface = string.Empty }))
                { Name = ThemeName },
                formats.Build()),
            new D.ObjectDefaults())
        { Name = ThemeName };
        part.Theme.AddNamespaceDeclaration("a", "http://schemas.openxmlformats.org/drawingml/2006/main");
    }

    private static D.RgbColorModelHex Rgb(string hex) => new() { Val = hex };

    private static IEnumerable<(bool Major, string Face)> Fonts(MainDocumentPart main)
    {
        IEnumerable<OpenXmlPartRootElement?> roots =
        [
            main.StyleDefinitionsPart?.Styles, main.Document,
            .. main.HeaderParts.Select(part => (OpenXmlPartRootElement?)part.Header),
            .. main.FooterParts.Select(part => (OpenXmlPartRootElement?)part.Footer),
            main.FootnotesPart?.Footnotes, main.EndnotesPart?.Endnotes,
        ];
        foreach (var root in roots.OfType<OpenXmlPartRootElement>())
            foreach (var fonts in root.Descendants<W.RunFonts>())
                if ((fonts.AsciiTheme?.Value ?? fonts.HighAnsiTheme?.Value) is { } slot && (fonts.Ascii?.Value ?? fonts.HighAnsi?.Value) is { Length: > 0 } face)
                    yield return (slot == W.ThemeFontValues.MajorHighAnsi || slot == W.ThemeFontValues.MajorAscii || slot == W.ThemeFontValues.MajorBidi || slot == W.ThemeFontValues.MajorEastAsia, face);
    }
}
