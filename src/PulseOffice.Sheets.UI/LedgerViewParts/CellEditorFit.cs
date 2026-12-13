using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;

namespace PulseOffice.Sheets.UI.LedgerViewParts;

internal readonly record struct CellEditorBox(Size Size, bool Wraps);

internal interface ICellEditorFit
{
    CellEditorBox Fit(TextBox editor, Rect cell, Size room, bool keepsColumn);
}

internal sealed class CellEditorFit : ICellEditorFit
{
    private const double LeastWidth = 60;
    private const double CaretRoom = 6;

    public CellEditorBox Fit(TextBox editor, Rect cell, Size room, bool keepsColumn)
    {
        ArgumentNullException.ThrowIfNull(editor);

        var frame = new Size(
            editor.BorderThickness.Left + editor.BorderThickness.Right + editor.Padding.Left + editor.Padding.Right + CaretRoom,
            editor.BorderThickness.Top + editor.BorderThickness.Bottom + editor.Padding.Top + editor.Padding.Bottom);
        var least = Math.Max(cell.Width, LeastWidth);
        var widest = keepsColumn || room.Width <= cell.X ? least : Math.Max(least, room.Width - cell.X);
        var tallest = room.Height <= cell.Y ? double.PositiveInfinity : Math.Max(cell.Height, room.Height - cell.Y);

        using var free = Lay(editor, TextWrapping.NoWrap, double.PositiveInfinity);
        var wraps = free.WidthIncludingTrailingWhitespace + frame.Width > widest;
        if (!wraps)
            return new CellEditorBox(new Size(
                Math.Max(least, Math.Ceiling(free.WidthIncludingTrailingWhitespace + frame.Width)),
                Tall(cell, free, frame, tallest)), false);

        using var wrapped = Lay(editor, TextWrapping.Wrap, Math.Max(1, widest - frame.Width));
        return new CellEditorBox(new Size(widest, Tall(cell, wrapped, frame, tallest)), true);
    }

    private double Tall(Rect cell, TextLayout layout, Size frame, double tallest) =>
        layout.TextLines.Count <= 1 ? cell.Height : Math.Min(tallest, Math.Max(cell.Height, Math.Ceiling(layout.Height + frame.Height)));

    private TextLayout Lay(TextBox editor, TextWrapping wrapping, double width) => new(
        editor.Text ?? string.Empty, new Typeface(editor.FontFamily, editor.FontStyle, editor.FontWeight), editor.FontSize, null,
        textWrapping: wrapping, maxWidth: width);
}
