using PulseOffice.Sheets.Styling;

namespace PulseOffice.Formats.OpenXml;

internal sealed class XlsxDefaultFont
{
    private const string NormalStyle = "Default";

    public CellFont Of(PulseOffice.Sheets.Workbook workbook)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        return workbook.NamedStyles.Find(NormalStyle) is { } normal
            ? workbook.NamedStyles.StyleOf(normal).Font
            : workbook.Styles.Get(StyleCatalog.DefaultStyleId).Font;
    }
}
