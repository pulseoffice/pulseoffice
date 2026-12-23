using DocumentFormat.OpenXml.Packaging;
using D = DocumentFormat.OpenXml.Drawing;

namespace PulseOffice.Formats.OpenXml;

internal sealed class XlsxThemeWriter
{
    private readonly OoxmlFormatScheme _formatScheme = new();

    private readonly XlsxDefaultFont _defaultFont = new();

    public void Write(WorkbookPart part, PulseOffice.Sheets.Workbook workbook)
    {
        var font = _defaultFont.Of(workbook).Family;
        var theme = part.AddNewPart<ThemePart>();
        theme.Theme = new D.Theme(
            new D.ThemeElements(
                Colours(workbook),
                new D.FontScheme(
                    new D.MajorFont(new D.LatinFont { Typeface = font }, new D.EastAsianFont { Typeface = string.Empty }, new D.ComplexScriptFont { Typeface = string.Empty }),
                    new D.MinorFont(new D.LatinFont { Typeface = font }, new D.EastAsianFont { Typeface = string.Empty }, new D.ComplexScriptFont { Typeface = string.Empty }))
                { Name = "Office" },
                _formatScheme.Build()),
            new D.ObjectDefaults())
        { Name = "Office Theme" };
        theme.Theme.AddNamespaceDeclaration("a", "http://schemas.openxmlformats.org/drawingml/2006/main");
    }

    private readonly PulseOffice.Sheets.Styling.WorkbookTheme _themes = new();

    private D.ColorScheme Colours(PulseOffice.Sheets.Workbook workbook)
    {
        var theme = _themes.Of(workbook) is { IsNeutral: false } found ? found : null;
        var accents = theme?.Accents.Select(hex => hex.TrimStart('#').ToUpperInvariant()).ToList()
            ?? [Accent(workbook, "Accent 1") ?? "4472C4", Accent(workbook, "Accent 2") ?? "ED7D31", Accent(workbook, "Accent 3") ?? "A5A5A5", "FFC000", "5B9BD5", "70AD47"];
        return new D.ColorScheme(
            new D.Dark1Color(new D.SystemColor { Val = D.SystemColorValues.WindowText, LastColor = "000000" }),
            new D.Light1Color(new D.SystemColor { Val = D.SystemColorValues.Window, LastColor = "FFFFFF" }),
            new D.Dark2Color(Rgb(theme?.HeadingColor.TrimStart('#').ToUpperInvariant() ?? "44546A")),
            new D.Light2Color(Rgb(theme?.NoteBackground.TrimStart('#').ToUpperInvariant() ?? "E7E6E6")),
            new D.Accent1Color(Rgb(accents[0])),
            new D.Accent2Color(Rgb(accents[1])),
            new D.Accent3Color(Rgb(accents[2])),
            new D.Accent4Color(Rgb(accents[3])),
            new D.Accent5Color(Rgb(accents[4])),
            new D.Accent6Color(Rgb(accents[5])),
            new D.Hyperlink(Rgb("0563C1")),
            new D.FollowedHyperlinkColor(Rgb("954F72")))
        { Name = theme is null ? "Office" : "PulseOffice " + char.ToUpperInvariant(theme.Key[0]) + theme.Key[1..] };
    }

    private readonly Dictionary<string, string> _neutral = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Accent 1"] = "#2563EB",
        ["Accent 2"] = "#16A34A",
        ["Accent 3"] = "#DC2626",
    };

    private string? Accent(PulseOffice.Sheets.Workbook workbook, string name) =>
        workbook.NamedStyles.Find(name) is { } named && workbook.NamedStyles.StyleOf(named).BackgroundHex is { Length: 7 } hex
            && !string.Equals(hex, _neutral[name], StringComparison.OrdinalIgnoreCase)
            ? hex[1..].ToUpperInvariant()
            : null;

    private D.RgbColorModelHex Rgb(string hex) => new() { Val = hex };
}
