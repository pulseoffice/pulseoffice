using PulseOffice.Sheets.Addressing;

namespace PulseOffice.Sheets.UI;

public interface ISheetCopyMarquee
{
    bool IsShown { get; }

    void Mark(Workbook workbook, Worksheet sheet, CellRange range);

    void Clear();

    CellRange? RangeOn(Workbook workbook, int sheetIndex);

    event EventHandler? Changed;
}

public sealed class SheetCopyMarquee : ISheetCopyMarquee
{
    private (WeakReference<Workbook> Workbook, WeakReference<Worksheet> Sheet, CellRange Range)? _marked;

    public event EventHandler? Changed;

    public bool IsShown => _marked is not null;

    public void Mark(Workbook workbook, Worksheet sheet, CellRange range)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        ArgumentNullException.ThrowIfNull(sheet);
        _marked = (new WeakReference<Workbook>(workbook), new WeakReference<Worksheet>(sheet), range);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Clear()
    {
        if (_marked is null) return;
        _marked = null;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public CellRange? RangeOn(Workbook workbook, int sheetIndex)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        if (_marked is not { } marked
            || !marked.Workbook.TryGetTarget(out var owner) || !ReferenceEquals(owner, workbook)
            || !marked.Sheet.TryGetTarget(out var sheet)
            || sheetIndex < 0 || sheetIndex >= workbook.Sheets.Count || !ReferenceEquals(workbook.Sheets[sheetIndex], sheet))
            return null;
        return marked.Range;
    }
}
