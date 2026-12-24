namespace PulseOffice.Drawing.Shapes;

public enum ShapeMerge
{
    Union,
    Combine,
    Fragment,
    Intersect,
    Subtract,
}

public sealed record MergeOperand(ShapeOutline Outline, double X, double Y, double Width, double Height)
{
    public double RotationDegrees { get; init; }

    public bool FlipHorizontal { get; init; }

    public bool FlipVertical { get; init; }
}

public sealed record MergedPiece(ShapeOutline Outline, double X, double Y, double Width, double Height);

public interface IShapeBooleans
{
    IReadOnlyList<MergedPiece> Merge(ShapeMerge operation, IReadOnlyList<MergeOperand> operands);
}

public sealed record MergeSource(PulseOffice.Document.Embedding.EmbeddedObject Content, double X, double Y, double Width, double Height)
{
    public double RotationDegrees { get; init; }
}

public sealed record MergeResult(Freeform.FreeformObject Shape, double X, double Y, double Width, double Height);

public interface IShapeMerging
{
    bool Merges(PulseOffice.Document.Embedding.EmbeddedObject content);

    IReadOnlyList<MergeResult> Merge(ShapeMerge operation, IReadOnlyList<MergeSource> sources, Func<string> nextId);
}

public sealed class ShapeMerging(IShapeBooleans booleans, IShapeGeometry geometry) : IShapeMerging
{
    public bool Merges(PulseOffice.Document.Embedding.EmbeddedObject content) => content is ShapeObject { Dimension: null } or Freeform.FreeformObject;

    public IReadOnlyList<MergeResult> Merge(ShapeMerge operation, IReadOnlyList<MergeSource> sources, Func<string> nextId)
    {
        ArgumentNullException.ThrowIfNull(sources);
        ArgumentNullException.ThrowIfNull(nextId);
        if (sources.Count < 2 || !sources.All(source => Merges(source.Content))) return [];
        var style = sources[0].Content switch
        {
            ShapeObject shape => shape.Style,
            Freeform.FreeformObject freeform => freeform.Style,
            _ => ShapeStyle.Default,
        };
        var operands = sources.Select(Operand).ToList();
        return [.. booleans.Merge(operation, operands).Select(piece =>
        {
            var id = nextId();
            return new MergeResult(new Freeform.FreeformObject
            {
                Id = id,
                Path = Freeform.FreeformPath.FromOutline(piece.Outline) with { Filled = true },
                Style = style,
            }, piece.X, piece.Y, piece.Width, piece.Height);
        })];
    }

    private MergeOperand Operand(MergeSource source) => source.Content switch
    {
        ShapeObject shape => new MergeOperand(geometry.Outline(shape, source.Width, source.Height), source.X, source.Y, source.Width, source.Height)
        {
            RotationDegrees = source.RotationDegrees + shape.RotationDegrees,
            FlipHorizontal = shape.FlipHorizontal,
            FlipVertical = shape.FlipVertical,
        },
        Freeform.FreeformObject freeform => new MergeOperand(freeform.Path.ToOutline(), source.X, source.Y, source.Width, source.Height)
        {
            RotationDegrees = source.RotationDegrees + freeform.RotationDegrees,
        },
        _ => new MergeOperand(ShapeOutline.Empty, source.X, source.Y, source.Width, source.Height),
    };
}
