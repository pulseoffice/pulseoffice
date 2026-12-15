using Avalonia;
using Avalonia.Media;
using PulseOffice.Text.Rich;

namespace PulseOffice.UI.Controls.Text.Rich;

public sealed class RunEffectsPainter(IHyperlinkAppearance links)
{
    private readonly RunText _runText = new();
    private readonly IBrush _shadow = new SolidColorBrush(Color.FromArgb(110, 0, 0, 0));

    public RunEffectsPainter() : this(new HyperlinkAppearance())
    {
    }

    public void PaintShadows(DrawingContext context, TypesetLine line, TypesetSegment segment, Point origin, TextFields fields) =>
        Each(line, segment, fields, run => run.Shadow, (run, area) =>
        {
            var offset = Math.Max(1, area.Bounds.Height * 0.06);
            var outline = segment.Text.BuildGeometry(origin);
            if (outline is null) return;
            using (context.PushClip(area.Bounds.Translate(new Vector(offset, offset))))
            using (context.PushTransform(Matrix.CreateTranslation(offset, offset)))
                context.DrawGeometry(_shadow, null, outline);
        }, origin);

    public void PaintOutlines(DrawingContext context, TypesetLine line, TypesetSegment segment, Point origin, TextFields fields, ITextTheme theme) =>
        Each(line, segment, fields, run => run.Outline, (run, area) =>
        {
            var outline = segment.Text.BuildGeometry(origin);
            if (outline is null) return;
            var pen = new Pen(new SolidColorBrush(Color.FromUInt32(links.Ink(run, theme))), Math.Max(0.6, area.Bounds.Height * 0.03));
            using (context.PushClip(area.Bounds.Inflate(pen.Thickness)))
                context.DrawGeometry(null, pen, outline);
        }, origin);

    private void Each(TypesetLine line, TypesetSegment segment, TextFields fields, Func<TextRun, bool> wanted, Action<TextRun, Geometry> paint, Point origin)
    {
        var position = line.Offset;
        foreach (var run in line.Paragraph.EffectiveRuns())
        {
            var length = _runText.Shown(run, fields).Length;
            var from = Math.Max(position, segment.Start);
            var to = Math.Min(position + length, segment.End);
            position += length;
            if (!wanted(run) || to <= from) continue;
            if (segment.Text.SafeHighlight(origin, from - segment.Start, to - from) is { } area && area.Bounds.Width > 0) paint(run, area);
        }
    }
}
