using PulseOffice.Sheets.Formatting;
using PulseOffice.Sheets.Styling;

namespace PulseOffice.Sheets.UI.GridParts.Painting;

internal sealed class CellHashRule
{
    public bool ShowsHashesWhenWide(FormattedCell presented, CellStyle style, bool alignRight) =>
        presented.AlignRight && alignRight
        || presented.CentredInGeneral && style.Horizontal == CellHorizontalAlignment.General;
}
