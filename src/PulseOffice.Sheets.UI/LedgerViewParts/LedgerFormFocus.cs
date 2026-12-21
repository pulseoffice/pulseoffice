using PulseOffice.Document.Forms;
using PulseOffice.Sheets;

namespace PulseOffice.Sheets.UI;

public sealed class LedgerFormFocus(IFormFocusOrder order)
{
    public void Start(Workbook workbook, SheetGridView grid)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        ArgumentNullException.ThrowIfNull(grid);
        if (grid.DesignMode || workbook.FormSettings is not { OpenInDesignMode: false, AutomaticFocus: true }) return;
        if (workbook.Sheets.ElementAtOrDefault(grid.SheetIndex)?.Objects is not { } objects) return;
        if (order.First([.. objects.Select(placed => placed.Content).OfType<FormControlObject>()]) is { } first)
            grid.SelectObject(objects.First(placed => ReferenceEquals(placed.Content, first)));
    }
}
