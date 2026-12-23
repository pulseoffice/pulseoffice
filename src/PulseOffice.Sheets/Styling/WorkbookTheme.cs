using PulseOffice.Document.Themes;

namespace PulseOffice.Sheets.Styling;

public interface IWorkbookTheme
{
    ThemePalette? Of(Workbook workbook);
}

public sealed class WorkbookTheme(IThemePalettes palettes) : IWorkbookTheme
{
    public WorkbookTheme() : this(new ThemePalettes())
    {
    }

    public ThemePalette? Of(Workbook workbook)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        string? Background(string name) => workbook.NamedStyles.Find(name) is { } named ? workbook.NamedStyles.StyleOf(named).BackgroundHex : null;
        var first = Background("Accent 1");
        var second = Background("Accent 2");
        var third = Background("Accent 3");
        return palettes.All.FirstOrDefault(palette =>
            string.Equals(first, palette.Accent1, StringComparison.OrdinalIgnoreCase)
            && string.Equals(second, palette.Accent2, StringComparison.OrdinalIgnoreCase)
            && string.Equals(third, palette.Accent3, StringComparison.OrdinalIgnoreCase));
    }
}
