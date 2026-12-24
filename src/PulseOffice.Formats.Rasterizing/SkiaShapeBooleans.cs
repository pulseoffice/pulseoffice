using PulseOffice.Drawing.Shapes;
using SkiaSharp;

namespace PulseOffice.Formats.Rasterizing;

public sealed class SkiaShapeBooleans : IShapeBooleans
{
    private const float Smallest = 0.01f;

    public IReadOnlyList<MergedPiece> Merge(ShapeMerge operation, IReadOnlyList<MergeOperand> operands)
    {
        ArgumentNullException.ThrowIfNull(operands);
        if (operands.Count < 2) return [];
        var paths = operands.Select(Path).ToList();
        try
        {
            var results = operation switch
            {
                ShapeMerge.Union => [Fold(paths, SKPathOp.Union)],
                ShapeMerge.Combine => [Fold(paths, SKPathOp.Xor)],
                ShapeMerge.Intersect => [Fold(paths, SKPathOp.Intersect)],
                ShapeMerge.Subtract => [Subtract(paths)],
                _ => Fragments(paths),
            };
            return [.. results.Select(Piece).OfType<MergedPiece>()];
        }
        finally
        {
            foreach (var path in paths) path.Dispose();
        }
    }

    private SKPath Fold(IReadOnlyList<SKPath> paths, SKPathOp operation)
    {
        var result = new SKPath(paths[0]);
        foreach (var path in paths.Skip(1))
        {
            using var previous = result;
            result = previous.Op(path, operation) ?? new SKPath();
        }
        return result;
    }

    private SKPath Subtract(IReadOnlyList<SKPath> paths)
    {
        using var rest = Fold([.. paths.Skip(1)], SKPathOp.Union);
        return paths[0].Op(rest, SKPathOp.Difference) ?? new SKPath();
    }

    private List<SKPath> Fragments(IReadOnlyList<SKPath> paths)
    {
        var pieces = new List<SKPath> { new(paths[0]) };
        foreach (var path in paths.Skip(1))
        {
            var next = new List<SKPath>();
            using var covered = Fold(pieces, SKPathOp.Union);
            foreach (var piece in pieces)
            {
                if (piece.Op(path, SKPathOp.Intersect) is { } inside) next.Add(inside);
                if (piece.Op(path, SKPathOp.Difference) is { } outside) next.Add(outside);
                piece.Dispose();
            }
            if (path.Op(covered, SKPathOp.Difference) is { } fresh) next.Add(fresh);
            pieces = next;
        }
        return pieces;
    }

    private MergedPiece? Piece(SKPath path)
    {
        using (path)
        {
            var bounds = path.TightBounds;
            if (path.IsEmpty || bounds.Width < Smallest || bounds.Height < Smallest) return null;
            var figures = new List<ShapeFigure>();
            var segments = new List<ShapeSegment>();
            ShapePoint Local(SKPoint point) => new((point.X - bounds.Left) / bounds.Width, (point.Y - bounds.Top) / bounds.Height);
            void Flush()
            {
                if (segments.Count > 1) figures.Add(new ShapeFigure([.. segments]));
                segments.Clear();
            }

            using var iterator = path.CreateRawIterator();
            var points = new SKPoint[4];
            SKPathVerb verb;
            while ((verb = iterator.Next(points)) != SKPathVerb.Done)
            {
                switch (verb)
                {
                    case SKPathVerb.Move:
                        Flush();
                        segments.Add(new MoveSegment(Local(points[0])));
                        break;
                    case SKPathVerb.Line:
                        segments.Add(new LineSegment(Local(points[1])));
                        break;
                    case SKPathVerb.Quad:
                        segments.Add(Cubic(points[0], points[1], points[2], Local));
                        break;
                    case SKPathVerb.Conic:
                        var quads = SKPath.ConvertConicToQuads(points[0], points[1], points[2], iterator.ConicWeight(), 2);
                        for (var index = 0; index + 2 < quads.Length; index += 2) segments.Add(Cubic(quads[index], quads[index + 1], quads[index + 2], Local));
                        break;
                    case SKPathVerb.Cubic:
                        segments.Add(new CubicSegment(Local(points[1]), Local(points[2]), Local(points[3])));
                        break;
                    case SKPathVerb.Close:
                        segments.Add(CloseSegment.Instance);
                        Flush();
                        break;
                }
            }
            Flush();
            return figures.Count == 0 ? null : new MergedPiece(new ShapeOutline(figures), bounds.Left, bounds.Top, bounds.Width, bounds.Height);
        }
    }

    private CubicSegment Cubic(SKPoint start, SKPoint control, SKPoint end, Func<SKPoint, ShapePoint> local) =>
        new(local(new SKPoint(start.X + 2f / 3 * (control.X - start.X), start.Y + 2f / 3 * (control.Y - start.Y))),
            local(new SKPoint(end.X + 2f / 3 * (control.X - end.X), end.Y + 2f / 3 * (control.Y - end.Y))),
            local(end));

    private SKPath Path(MergeOperand operand)
    {
        var path = new SKPath { FillType = SKPathFillType.Winding };
        var scaled = operand.Outline.Scaled(operand.Width, operand.Height);
        foreach (var figure in scaled.Figures.Where(figure => figure.Filled))
            foreach (var segment in figure.Segments)
            {
                switch (segment)
                {
                    case MoveSegment move: path.MoveTo(Point(move.To)); break;
                    case LineSegment line: path.LineTo(Point(line.To)); break;
                    case CubicSegment cubic: path.CubicTo(Point(cubic.First), Point(cubic.Second), Point(cubic.To)); break;
                    case ArcSegment arc:
                        path.ArcTo(new SKPoint((float)arc.RadiusX, (float)arc.RadiusY), (float)arc.Rotation,
                            arc.LargeArc ? SKPathArcSize.Large : SKPathArcSize.Small,
                            arc.Clockwise ? SKPathDirection.Clockwise : SKPathDirection.CounterClockwise, Point(arc.To));
                        break;
                    case CloseSegment: path.Close(); break;
                }
            }
        var (centreX, centreY) = ((float)(operand.Width / 2), (float)(operand.Height / 2));
        var matrix = SKMatrix.CreateScale(operand.FlipHorizontal ? -1 : 1, operand.FlipVertical ? -1 : 1, centreX, centreY);
        matrix = matrix.PostConcat(SKMatrix.CreateRotationDegrees((float)operand.RotationDegrees, centreX, centreY));
        matrix = matrix.PostConcat(SKMatrix.CreateTranslation((float)operand.X, (float)operand.Y));
        path.Transform(matrix);
        return path;
    }

    private SKPoint Point(ShapePoint point) => new((float)point.X, (float)point.Y);
}
