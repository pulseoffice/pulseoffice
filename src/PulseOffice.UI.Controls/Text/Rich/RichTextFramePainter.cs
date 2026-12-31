using Avalonia;
using Avalonia.Media;
using PulseOffice.Text.Rich;
using PulseOffice.Text.Spelling;

namespace PulseOffice.UI.Controls.Text.Rich;

public sealed record RichTextScene(
    DrawingContext Context, Rect Bounds, double Scale, ITextTheme Theme, TextFields Fields,
    Func<TextParagraph, IReadOnlyList<WordSpan>>? Proofing = null)
{
    public IPaintedTextLines? Painted { get; init; }

    public Func<string, IReadOnlyList<WordSpan>>? Found { get; init; }

    public IBrush? FoundFill { get; init; }
}

public interface IRichTextFramePainter
{
    void Paint(RichTextScene scene, RichText text);
}

public sealed class RichTextFramePainter(ITextFrameComposer composer, IBulletPictureBitmaps pictures, IRichTextLineBoxes boxes) : IRichTextFramePainter
{
    public RichTextFramePainter(ITextFrameComposer composer) : this(composer, new BulletPictureBitmaps())
    {
    }

    public RichTextFramePainter(ITextFrameComposer composer, IBulletPictureBitmaps pictures) : this(composer, pictures, new RichTextLineBoxes())
    {
    }

    private readonly SpellingWaves _waves = new();
    private readonly RunText _runText = new();
    private readonly UprightGlyphs _upright = new();
    private readonly RunEffectsPainter _effects = new();

    public void Paint(RichTextScene scene, RichText text)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(text);

        var composed = composer.Compose(text, scene.Bounds, scene.Theme, scene.Fields, scene.Scale);
        using (scene.Context.PushTransform(composed.Placement))
            PaintLines(scene, composed);
        scene.Painted?.Painted(boxes.Of(text, composed));
    }

    private void PaintLines(RichTextScene scene, ComposedTextFrame composed)
    {
        for (var index = 0; index < composed.Lines.Count; index++)
        {
            var line = composed.Lines[index];
            if (line.Label is { } label) scene.Context.DrawText(label, new Point(composed.Left(index) + line.LabelX, composed.Tops[index] + line.LabelY));
            if (line.Picture is { } picture) PaintPicture(scene, picture, picture.Box.Translate(new Vector(composed.Left(index), composed.Tops[index])), line);
            var words = scene.Proofing is { } proofing && line.Paragraph.EffectiveRuns().All(run => run.Field == TextFieldKind.None)
                ? proofing(line.Paragraph)
                : null;
            var found = scene.Found is { } finder && scene.FoundFill is not null ? finder(line.Paragraph.Text) : null;
            foreach (var segment in line.Segments)
            {
                var origin = composed.Origin(index, segment);
                PaintHighlights(scene, line, segment, origin);
                if (found is { Count: > 0 }) PaintFound(scene, Drawn(line, found), segment, origin);
                _effects.PaintShadows(scene.Context, line, segment, origin, scene.Fields);
                scene.Context.DrawText(segment.Text, origin);
                _effects.PaintOutlines(scene.Context, line, segment, origin, scene.Fields, scene.Theme);
                _upright.Paint(scene.Context, segment.Text, origin, segment.Start, segment.Upright);
                if (words is not null) _waves.Paint(scene.Context, segment.Text, origin, -segment.Start, Within(Drawn(line, words), segment), scene.Scale);
            }
        }
    }

    private void PaintPicture(RichTextScene scene, TypesetBulletPicture picture, Rect box, TypesetLine line)
    {
        if (box.Width <= 0 || box.Height <= 0 || line.Paragraph.BulletSymbol is { Transparent: true }) return;
        if (pictures.For(picture.Picture.Data) is { } bitmap)
        {
            scene.Context.DrawImage(bitmap, new Rect(bitmap.Size), box);
            return;
        }
        var ink = Color.FromUInt32(line.Paragraph.Color ?? scene.Theme.Resolve(line.Paragraph.ColorRole ?? ColorRole.Text));
        scene.Context.DrawRectangle(null, new Pen(new SolidColorBrush(ink), Math.Max(0.5, scene.Scale * 10)), box);
    }

    private void PaintHighlights(RichTextScene scene, TypesetLine line, TypesetSegment segment, Point origin)
    {
        var position = line.Offset;
        foreach (var run in line.Paragraph.EffectiveRuns())
        {
            var length = _runText.Shown(run, scene.Fields).Length;
            var from = Math.Max(position, segment.Start);
            var to = Math.Min(position + length, segment.End);
            position += length;
            if (run.Highlight is not { } colour || to <= from) continue;

            var area = segment.Text.SafeHighlight(origin, from - segment.Start, to - from);
            if (area is not null) scene.Context.DrawGeometry(new SolidColorBrush(Color.FromUInt32(colour)), null, area);
        }
    }

    private void PaintFound(RichTextScene scene, IReadOnlyList<WordSpan> found, TypesetSegment segment, Point origin)
    {
        foreach (var span in found)
        {
            var from = Math.Max(span.Start, segment.Start);
            var to = Math.Min(span.Start + span.Length, segment.End);
            if (to <= from) continue;
            var area = segment.Text.SafeHighlight(origin, from - segment.Start, to - from);
            if (area is not null) scene.Context.DrawGeometry(scene.FoundFill, null, area);
        }
    }

    private IReadOnlyList<WordSpan> Drawn(TypesetLine line, IReadOnlyList<WordSpan> words) =>
        [.. words.Select(word => line.ContentOf(word.Start) is var start ? word with { Start = start, Length = line.ContentOf(word.Start + word.Length) - start } : word)];

    private IReadOnlyList<WordSpan> Within(IReadOnlyList<WordSpan> words, TypesetSegment segment) =>
        [.. words.Where(word => word.Start >= segment.Start && word.Start + word.Length <= segment.End)];
}
