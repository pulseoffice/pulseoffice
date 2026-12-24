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

    public bool HoldsText { get; init; } = Content is ShapeObject { Text.Length: > 0 };
}

public sealed record MergeResult(PulseOffice.Document.Embedding.EmbeddedObject Shape, double X, double Y, double Width, double Height);

public interface IShapeMerging
{
    bool Merges(PulseOffice.Document.Embedding.EmbeddedObject content);

    IReadOnlyList<MergeResult> Merge(ShapeMerge operation, IReadOnlyList<MergeSource> sources, Func<string> nextId);
}

public sealed class ShapeMerging(IShapeBooleans booleans, IShapeGeometry geometry, Geometry.ILiteralPathGeometry? literal = null) : IShapeMerging
{
    private readonly Geometry.ILiteralPathGeometry _literal = literal ?? new Geometry.LiteralPathGeometry();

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
        return [.. booleans.Merge(operation, operands).Select((piece, index) =>
        {
            var id = nextId();
            if (index == 0 && sources[0] is { HoldsText: true, Content: ShapeObject holder }) return new MergeResult(Holding(holder, id, piece.Outline), piece.X, piece.Y, piece.Width, piece.Height);
            return new MergeResult(new Freeform.FreeformObject
            {
                Id = id,
                Path = Freeform.FreeformPath.FromOutline(piece.Outline) with { Filled = true },
                Style = style,
            }, piece.X, piece.Y, piece.Width, piece.Height);
        })];
    }

    private ShapeObject Holding(ShapeObject holder, string id, ShapeOutline outline) => new()
    {
        Id = id,
        Shape = ShapeKind.Rectangle,
        Computed = _literal.From(outline),
        Style = holder.Style,
        Text = holder.Text,
        Runs = holder.Runs,
        Lists = holder.Lists,
        Directions = holder.Directions,
        Alignments = holder.Alignments,
    };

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
