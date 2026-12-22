using PulseOffice.Foundation.Units;
using PulseOffice.Sheets.Addressing;

namespace PulseOffice.Sheets.UI.Slicers;

public sealed record SlicerSpot(CellAddress Anchor, Twip OffsetX);

public interface ISlicerPlacement
{
    SlicerSpot Beside(Worksheet sheet, CellAddress start, DocumentSize size, IReadOnlyCollection<PlacedObject> others);
}

public sealed class SlicerPlacement : ISlicerPlacement
{
    private const int GapTwips = 180;

    public SlicerSpot Beside(Worksheet sheet, CellAddress start, DocumentSize size, IReadOnlyCollection<PlacedObject> others)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        ArgumentNullException.ThrowIfNull(others);
        var layout = sheet.Layout;
        var top = layout.RowOffset(start.Row).Value;
        var bottom = top + size.Height.Value;
        var left = layout.ColumnOffset(start.Column).Value;
        var boxes = others.Select(other => Box(layout, other)).Where(box => box.Top < bottom && box.Bottom > top).ToList();
        for (var moved = true; moved;)
        {
            moved = false;
            foreach (var box in boxes)
                if (box.Left < left + size.Width.Value && box.Right > left)
                {
                    left = box.Right + GapTwips;
                    moved = true;
                }
        }

        var column = start.Column;
        while (column + 1 < CellAddress.MaxColumns && layout.ColumnOffset(column + 1).Value <= left) column++;
        return new SlicerSpot(new CellAddress(start.Row, column), new Twip(left - layout.ColumnOffset(column).Value));
    }

    private (int Left, int Top, int Right, int Bottom) Box(SheetLayout layout, PlacedObject placed)
    {
        var left = layout.ColumnOffset(placed.Anchor.Column).Value + placed.OffsetX.Value;
        var top = layout.RowOffset(placed.Anchor.Row).Value + placed.OffsetY.Value;
        return (left, top, left + placed.Size.Width.Value, top + placed.Size.Height.Value);
    }
}
