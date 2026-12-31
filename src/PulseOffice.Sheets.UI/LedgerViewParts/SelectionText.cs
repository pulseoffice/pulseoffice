using PulseOffice.Sheets.Addressing;

namespace PulseOffice.Sheets.UI.LedgerViewParts;

internal sealed class SelectionText
{
    private const int ShownAreas = 16;

    public string Of(SheetSelection selection, char separator)
    {
        if (!selection.HasSeveralAreas) return selection.IsSingleCell ? selection.Active.ToA1() : selection.Range.ToString();
        var shown = string.Join(separator, selection.Areas.Take(ShownAreas).Select(area => area.ToString()));
        return selection.Areas.Count > ShownAreas ? shown + separator + "…" : shown;
    }
}
