using PulseOffice.Drawing.Freeform;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Formats.Rasterizing;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round409MergeShapesTests
{
    private readonly ShapeMerging _merging = new(new SkiaShapeBooleans(), new ShapeGeometry());

    private MergeSource Square(string id, double x) =>
        new(new ShapeObject { Id = id, Shape = ShapeKind.Rectangle, Style = ShapeStyle.Default with { Fill = ShapeFill.Default with { ColorHex = id == "a" ? "#FF0000" : "#00FF00" } } }, x, 0, 100, 100);

    private FreeformObject Freeform(MergeResult result) => Assert.IsType<FreeformObject>(result.Shape);

    private IReadOnlyList<MergeResult> Merge(ShapeMerge operation)
    {
        var next = 0;
        return _merging.Merge(operation, [Square("a", 0), Square("b", 50)], () => $"m{++next}");
    }

    [Theory]
    [InlineData(ShapeMerge.Union, 1, 0, 150)]
    [InlineData(ShapeMerge.Intersect, 1, 50, 50)]
    [InlineData(ShapeMerge.Subtract, 1, 0, 50)]
    public void Two_overlapping_squares_merge_into_one_freeform(ShapeMerge operation, int pieces, double left, double width)
    {
        var merged = Merge(operation);
        Assert.Equal(pieces, merged.Count);
        Assert.Equal(left, merged[0].X, 1);
        Assert.Equal(width, merged[0].Width, 1);
        Assert.Equal("#FF0000", Freeform(merged[0]).Style.Fill.ColorHex);
        Assert.True(Freeform(merged[0]).Path.Filled);
    }

    [Fact]
    public void Fragment_splits_the_overlap_into_its_own_pieces()
    {
        Assert.Equal(3, Merge(ShapeMerge.Fragment).Count);
    }

    [Fact]
    public void Combine_leaves_a_hole_where_the_shapes_overlap()
    {
        var merged = Assert.Single(Merge(ShapeMerge.Combine));
        Assert.Equal(150, merged.Width, 1);
        Assert.True(Freeform(merged).Path.Figures.Count >= 2);
    }

    [Fact]
    public void Folio_and_Ledger_replace_the_selected_shapes_through_the_same_service()
    {
        var sheet = new PulseOffice.Sheets.Workbook().AddSheet("S");
        var objects = new[] { "a", "b" }.Select((id, index) => new PulseOffice.Sheets.PlacedObject
        {
            Id = id,
            Content = new ShapeObject { Id = id, Shape = ShapeKind.Ellipse },
            Anchor = new PulseOffice.Sheets.Addressing.CellAddress(0, 0),
            OffsetX = PulseOffice.Foundation.Units.Twip.FromPoints(index * 30),
            Size = new PulseOffice.Foundation.Units.DocumentSize(PulseOffice.Foundation.Units.Twip.FromPoints(60), PulseOffice.Foundation.Units.Twip.FromPoints(60)),
        }).ToList();
        var placed = Assert.Single(new PulseOffice.Sheets.SheetShapeMerging(_merging, new PulseOffice.Sheets.SheetPlacement()).Merge(sheet, objects, ShapeMerge.Union, () => "u"));
        Assert.IsType<FreeformObject>(placed.Content);

        var document = new PulseOffice.Documents.TextDocument();
        foreach (var id in new[] { "x", "y" })
            document.Objects.Add(new PulseOffice.Documents.Objects.AnchoredObject(id, new PulseOffice.Documents.Objects.PageAnchor(1),
                new PulseOffice.Documents.Objects.EmbeddedContent(new ShapeObject { Id = id, Shape = ShapeKind.Rectangle }),
                new PulseOffice.Foundation.Units.DocumentSize(PulseOffice.Foundation.Units.Twip.FromPoints(40), PulseOffice.Foundation.Units.Twip.FromPoints(40))));
        var ids = new PulseOffice.Documents.Objects.ObjectMerging(_merging).Merge(document, new PulseOffice.Document.Commands.UndoStack(),
            [new("x", 0, 0, 40, 40), new("y", 20, 20, 40, 40)], 0, ShapeMerge.Intersect);
        Assert.Single(ids);
        Assert.Null(document.Objects.Find("x"));
    }
}
