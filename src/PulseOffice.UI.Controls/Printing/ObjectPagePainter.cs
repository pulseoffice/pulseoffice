using Avalonia;
using Avalonia.Media;
using PulseOffice.Document.Embedding;
using PulseOffice.Drawing.Printing;
using PulseOffice.Foundation.Units;
using PulseOffice.Printing;
using PulseOffice.UI.Controls.Shapes;
using AvaloniaDrawing = Avalonia.Media.Drawing;

namespace PulseOffice.UI.Controls.Printing;

public sealed record ObjectPageScene(EmbeddedObject Content, Rect Bounds, double RotationDegrees, Action<DrawingContext, ShapePart> Paint, Action<AvaloniaDrawing, Rect> Picture)
{
    public bool Mirrored { get; init; }
}

public interface IObjectPagePainter
{
    bool PaintAffected(IPageCanvas canvas, ObjectPageScene scene);

    bool PaintExact(IPageCanvas canvas, ObjectPageScene scene);
}

public sealed class ObjectPagePainter(IObjectPathBuilder paths, IDrawingReplay replay) : IObjectPagePainter
{
    public ObjectPagePainter() : this(new ObjectPathBuilder(), new DrawingReplay())
    {
    }

    public bool PaintAffected(IPageCanvas canvas, ObjectPageScene scene)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(scene);
        if (!paths.HasEffects(scene.Content)) return false;
        if (scene.Mirrored || paths.ExactBody(scene.Content) is not { } body)
        {
            if (Part(scene, ShapePart.Whole) is not { } whole) return false;
            whole.Paint(canvas, scene.Picture);
            return true;
        }

        if (Part(scene, ShapePart.EffectsBehind) is not { } behind || Part(scene, ShapePart.EffectsOver) is not { } over || Part(scene, ShapePart.Text) is not { } text) return false;
        behind.Paint(canvas, scene.Picture);
        PaintPaths(canvas, body, scene);
        over.Paint(canvas, scene.Picture);
        text.Paint(canvas, scene.Picture);
        return true;
    }

    public bool PaintExact(IPageCanvas canvas, ObjectPageScene scene)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(scene);
        if (!paths.IsExact(scene.Content) || Part(scene, ShapePart.Text) is not { } text) return false;
        PaintPaths(canvas, scene.Content, scene);
        text.Paint(canvas, scene.Picture);
        return true;
    }

    private void PaintPaths(IPageCanvas canvas, EmbeddedObject content, ObjectPageScene scene)
    {
        var bounds = new DocumentRect(Twip.FromPoints(scene.Bounds.X), Twip.FromPoints(scene.Bounds.Y), Twip.FromPoints(scene.Bounds.Width), Twip.FromPoints(scene.Bounds.Height));
        foreach (var path in paths.Build(content, bounds))
            canvas.DrawPath(scene.RotationDegrees == 0 ? path : path with { RotationDegrees = path.RotationDegrees + scene.RotationDegrees });
    }

    private DrawingParts? Part(ObjectPageScene scene, ShapePart part)
    {
        var recording = new DrawingGroup();
        try
        {
            using var context = recording.Open();
            scene.Paint(context, part);
        }
        catch (NotImplementedException)
        {
            return null;
        }
        return replay.Split(recording);
    }
}
