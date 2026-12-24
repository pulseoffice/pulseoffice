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

public sealed class EmbeddedVectorPainter(IContentPainter painter, IDrawingReplay replay, IEmbeddedRasterizer rasterizer, IObjectPagePainter pages) : IEmbeddedVectorPainter
{
    public bool Paint(IPageCanvas canvas, EmbeddedObject content, LayoutRect bounds, ObjectTransform transform, string? language)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (!painter.CanPaint(content)) return false;
        var area = new Rect(bounds.X, bounds.Y, Math.Max(0, bounds.Width), Math.Max(0, bounds.Height));
        if (area.Width > 0 && area.Height > 0 && pages.PaintAffected(canvas, new ObjectPageScene(content, area, transform.RotationDegrees,
            (context, part) =>
            {
                using var turn = context.PushTransform(transform.Around(area));
                painter.Paint(context, content, area, 1, new PulseOffice.UI.Controls.Shapes.ShapeSurroundings { Language = language, Part = part });
            },
            (drawing, ink) => Picture(canvas, drawing, ink)) { Mirrored = transform.Flipped })) return true;

        if (content is not (FormulaObject or ChartDefinition) || transform.RotationDegrees != 0 || transform.Flipped) return false;
        if (area.Width <= 0 || area.Height <= 0) return true;
        var recording = new DrawingGroup();
        try
        {
            using var context = recording.Open();
            using var clip = context.PushClip(area);
            painter.Paint(context, content, area, 1, new PulseOffice.UI.Controls.Shapes.ShapeSurroundings { Language = language });
        }
        catch (NotImplementedException)
        {
            return false;
        }
        replay.Split(recording).Paint(canvas, (drawing, ink) => Picture(canvas, drawing, ink));
        return true;
    }

    private void Picture(IPageCanvas canvas, Avalonia.Media.Drawing drawing, Rect ink)
    {
        if (rasterizer.Rasterize(drawing, new LayoutRect(ink.X, ink.Y, ink.Width, ink.Height)) is { } image)
            canvas.DrawImage(image, new DocumentRect(Twip.FromPoints(ink.X), Twip.FromPoints(ink.Y), Twip.FromPoints(ink.Width), Twip.FromPoints(ink.Height)));
    }
}
