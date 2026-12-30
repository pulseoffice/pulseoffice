using Avalonia.Controls;
using Avalonia.Input;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Recalculation;

namespace PulseOffice.Sheets.UI.LedgerViewParts;

internal sealed class LedgerEntryKeys
{
    public (int Rows, int Columns) ArrowStep(Key key, bool mirrored) => key switch
    {
        Key.Left => (0, mirrored ? 1 : -1),
        Key.Right => (0, mirrored ? -1 : 1),
        Key.Up => (-1, 0),
        Key.Down => (1, 0),
        _ => (0, 0),
    };

    public Engine.Operations.IReferenceCycler References { get; set; } = new Engine.Operations.ReferenceCycler();

    public bool CycleReference(TextBox box, KeyEventArgs e)
    {
        if (e.Key != Key.F4 || e.KeyModifiers != KeyModifiers.None) return false;
        var text = box.Text ?? string.Empty;
        if (!text.StartsWith('=')) return false;

        var cycled = References.CycleAt(text, box.CaretIndex);
        box.Text = cycled.Text;
        box.CaretIndex = Math.Clamp(cycled.Caret, 0, cycled.Text.Length);
        e.Handled = true;
        return true;
    }

    public bool IsArrayEntry(KeyEventArgs e) =>
        e.Key == Key.Enter && e.KeyModifiers.HasFlag(PulseOffice.UI.Controls.Shortcuts.ShortcutGesture.Primary) && e.KeyModifiers.HasFlag(KeyModifiers.Shift);

    public CellRange ArrayArea(Workbook workbook, SheetSelection selection, SheetCell edited) =>
        selection.IsSingleCell && workbook.Sheets[edited.SheetIndex][edited.Address].ArrayFormulaRange is { } existing
            ? existing
            : selection.Range;

    public void InsertLineBreak(TextBox box)
    {
        var text = box.Text ?? string.Empty;
        var start = Math.Min(box.SelectionStart, box.SelectionEnd);
        var end = Math.Max(box.SelectionStart, box.SelectionEnd);
        box.Text = string.Concat(text.AsSpan(0, start), "\n", text.AsSpan(end));
        box.CaretIndex = start + 1;
    }
}
