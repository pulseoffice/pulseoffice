using PulseOffice.Drawing.Shapes;
using PulseOffice.Foundation.Units;
using PulseOffice.Sheets.Addressing;

namespace PulseOffice.Sheets;

public interface ISheetShapeMerging
{
    bool Merges(IReadOnlyList<PlacedObject> objects);

    IReadOnlyList<PlacedObject> Merge(Worksheet sheet, IReadOnlyList<PlacedObject> objects, ShapeMerge operation, Func<string> nextId);
}

public sealed class SheetShapeMerging(IShapeMerging merging, ISheetPlacement placement) : ISheetShapeMerging
{
    public bool Merges(IReadOnlyList<PlacedObject> objects)
    {
        ArgumentNullException.ThrowIfNull(objects);
        return objects.Count >= 2 && objects.All(placed => merging.Merges(placed.Content));
    }

    public IReadOnlyList<PlacedObject> Merge(Worksheet sheet, IReadOnlyList<PlacedObject> objects, ShapeMerge operation, Func<string> nextId)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        if (!Merges(objects)) return [];
        var origin = new CellAddress(objects.Min(placed => placed.Anchor.Row), objects.Min(placed => placed.Anchor.Column));
        var sources = objects.Select(placed => placement.Box(sheet.Layout, origin, placed))
            .Zip(objects, (box, placed) => new MergeSource(placed.Content, box.Left.Value, box.Top.Value, box.Width.Value, box.Height.Value))
            .ToList();
        var z = objects.Min(placed => placed.ZOrder);
        return [.. merging.Merge(operation, sources, nextId).Select((piece, index) =>
        {
            var size = new DocumentSize(Rounded(piece.Width), Rounded(piece.Height));
            var placed = new PlacedObject { Id = piece.Shape.Id, Content = piece.Shape, Anchor = origin, Size = size, ZOrder = z + index };
            return placement.Place(sheet.Layout, origin, placed, new PlacementBox(Rounded(piece.X), Rounded(piece.Y), size.Width, size.Height));
        })];
    }

    private Twip Rounded(double value) => new((int)Math.Round(value));
}
