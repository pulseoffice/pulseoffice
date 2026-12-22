using Avalonia;
using Avalonia.Media;
using PulseOffice.Charts;
using PulseOffice.Document.Embedding;
using PulseOffice.Documents.Layout.Tree;
using PulseOffice.Foundation.Units;
using PulseOffice.Printing;
using PulseOffice.UI.Controls.Printing;
using PulseOffice.UI.Embedding;

namespace PulseOffice.Documents.UI.Rendering;

public interface IEmbeddedVectorPainter
{
    bool Paint(IPageCanvas canvas, EmbeddedObject content, LayoutRect bounds, ObjectTransform transform, string? language);
}

public sealed class EmbeddedVectorPainter(IContentPainter painter, IDrawingReplay replay, IEmbeddedRasterizer rasterizer) : IEmbeddedVectorPainter
{
    public bool Paint(IPageCanvas canvas, EmbeddedObject content, LayoutRect bounds, ObjectTransform transform, string? language)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (content is not (FormulaObject or ChartDefinition) || transform.RotationDegrees != 0 || transform.Flipped || !painter.CanPaint(content)) return false;
        if (bounds.Width <= 0 || bounds.Height <= 0) return true;
        var recording = new DrawingGroup();
        try
        {
            using var context = recording.Open();
            using var clip = context.PushClip(new Rect(bounds.X, bounds.Y, bounds.Width, bounds.Height));
            painter.Paint(context, content, new Rect(bounds.X, bounds.Y, bounds.Width, bounds.Height), 1, new PulseOffice.UI.Controls.Shapes.ShapeSurroundings { Language = language });
        }
        catch (NotImplementedException)
        {
            return false;
        }
        var parts = replay.Split(recording);
        if (parts.Rest is { } rest && rasterizer.Rasterize(rest, bounds) is { } image)
            canvas.DrawImage(image, new DocumentRect(Twip.FromPoints(bounds.X), Twip.FromPoints(bounds.Y), Twip.FromPoints(bounds.Width), Twip.FromPoints(bounds.Height)));
        parts.PaintVector(canvas);
        return true;
    }
}
