using Avalonia;
using Avalonia.Media;

namespace PulseOffice.Presentations.UI.Rendering;

public interface IRecordedSilhouette
{
    Geometry? Of(Avalonia.Media.Drawing drawing);
}

public sealed class RecordedSilhouette : IRecordedSilhouette
{
    public Geometry? Of(Avalonia.Media.Drawing drawing)
    {
        ArgumentNullException.ThrowIfNull(drawing);
        var pieces = new List<Geometry>();
        var writing = new List<Rect>();
        Collect(drawing, Matrix.Identity, pieces, writing);
        var solid = pieces.Aggregate((Geometry?)null, Joined);
        return writing.Where(line => solid is null || !solid.Bounds.Contains(line)).Aggregate(solid, (whole, line) => Joined(whole, new RectangleGeometry(line)));
    }

    private Geometry Joined(Geometry? whole, Geometry piece) => whole is null ? piece : new CombinedGeometry(GeometryCombineMode.Union, whole, piece);

    private void Collect(Avalonia.Media.Drawing drawing, Matrix transform, List<Geometry> pieces, List<Rect> writing)
    {
        switch (drawing)
        {
            case DrawingGroup { OpacityMask: null, Effect: null } group:
                var inner = group.Transform is { } local ? local.Value * transform : transform;
                foreach (var child in group.Children) Collect(child, inner, pieces, writing);
                break;
            case GeometryDrawing { Geometry: { } geometry } shape:
                if (shape.Brush is not null) pieces.Add(Placed(geometry, transform));
                if (shape.Pen is { } pen) pieces.Add(Placed(geometry.GetWidenedGeometry(pen), transform));
                break;
            case ImageDrawing picture:
                pieces.Add(Placed(new RectangleGeometry(picture.Rect), transform));
                break;
            case GlyphRunDrawing text:
                writing.Add(text.GetBounds().TransformToAABB(transform));
                break;
        }
    }

    private Geometry Placed(Geometry geometry, Matrix transform) =>
        new GeometryGroup { FillRule = FillRule.NonZero, Children = [geometry], Transform = new MatrixTransform(transform) };
}
