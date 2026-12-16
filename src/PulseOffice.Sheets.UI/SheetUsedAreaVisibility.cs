using PulseOffice.Sheets.Addressing;

namespace PulseOffice.Sheets.UI;

public interface ISheetUsedAreaVisibility
{
    bool HideOutside(Worksheet sheet);

    void ShowAll(Worksheet sheet);
}

public sealed class SheetUsedAreaVisibility : ISheetUsedAreaVisibility
{
    public bool HideOutside(Worksheet sheet)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        var lastRow = Math.Max(sheet.LastUsedRow, sheet.Objects.Select(placed => placed.Anchor.Row).DefaultIfEmpty(-1).Max());
        var lastColumn = Math.Max(sheet.LastUsedColumn, sheet.Objects.Select(placed => placed.Anchor.Column).DefaultIfEmpty(-1).Max());
        if (lastRow < 0 || lastColumn < 0) return false;
        sheet.Layout.HideRows(lastRow + 1, CellAddress.MaxRows - 1);
        sheet.Layout.HideColumns(lastColumn + 1, CellAddress.MaxColumns - 1);
        return true;
    }

    public void ShowAll(Worksheet sheet)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        var filtered = sheet.Layout.RowsHiddenByFilter;
        var first = 0;
        foreach (var row in filtered.Order())
        {
            if (row > first) sheet.Layout.ShowRows(first, row - 1);
            first = row + 1;
        }
        if (first < CellAddress.MaxRows) sheet.Layout.ShowRows(first, CellAddress.MaxRows - 1);
        sheet.Layout.ShowColumns(0, CellAddress.MaxColumns - 1);
    }
}
