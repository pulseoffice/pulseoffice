using PulseOffice.UI.Controls.Text.Rich;
using Avalonia;
using Avalonia.Media;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Formatting;
using PulseOffice.Sheets.Styling;

namespace PulseOffice.Sheets.UI.GridParts.Painting;

internal readonly record struct CellForeground(IBrush Brush, CellInkOrigin Origin);

internal sealed class CellValuePainter(GridViewport viewport, GridRenderServices services, GridDisplayOptions options, IGridTheme theme)
{
    private readonly CellHashRule _hashes = new();

    private const double AnnotatedOpacity = 0.3;
    private const double ShadowOffset = 2;
    private static readonly Color ShadowInk = Color.FromArgb(120, 0, 0, 0);

    public void Paint(
        DrawingContext context, FormattedCell presented, CellStyle style, CellForeground ink, Rect bounds,
        Rect? spill = null, CellAddress? address = null, IReadOnlyList<Color>? painted = null)
    {
        using var upright = viewport.Unmirrored(context, bounds);
        var brush = Ink(presented, style, ink, painted ?? []);

        var read = services.Reading.Read(presented, style);
        var shown = services.AsianText.Prepare(read.Text, style.Asian);
        var text = Layout(shown, brush, style.Font, read.RightToLeft);

        var padding = 3.0 + style.Indent * 8;

        var alignRight = style.Horizontal switch
        {
            CellHorizontalAlignment.Right => true,
            CellHorizontalAlignment.Left or CellHorizontalAlignment.Justify
                or CellHorizontalAlignment.Fill or CellHorizontalAlignment.Center => false,
            _ => style.GeneralAlignsRight(presented.AlignRight, presented.Text),
        };

        var centred = style.Horizontal == CellHorizontalAlignment.Center
            || style.Horizontal == CellHorizontalAlignment.General && presented.CentredInGeneral;
        var x = centred
            ? bounds.X + (bounds.Width - text.Width) / 2
            : alignRight
                ? bounds.Right - text.Width - padding
                : bounds.X + padding;

        var box = new CellBox(bounds.X, bounds.Y, bounds.Width, bounds.Height);
        var placement = services.TextPlacement;

        if (style.WrapText && style.RotationDegrees % 360 == 0 && !presented.AlignRight
            && text.Width > bounds.Width - padding * 2)
        {
            var hanging = services.AsianText.Hangs(presented.Text, style.Asian) ? text.Height * 0.8 : 0;
            services.TextComposer.Wrap(text, bounds.Width - padding * 2 + hanging,
                style.Horizontal == CellHorizontalAlignment.General && alignRight ? CellHorizontalAlignment.Right : style.Horizontal);
            var wrappedOrigin = new Point(bounds.X + padding, placement.Top(box, text.Height, style.Vertical, 1));
            using (context.PushClip(bounds))
            {
                DrawAnnotated(context, text, shown, address, wrappedOrigin);
                context.DrawText(text, wrappedOrigin);
            }
            return;
        }

        if (style.RotationDegrees % 360 != 0)
        {
            var (centreX, centreY) = placement.RotatedCentre(
                box, text.Width, text.Height, style.RotationDegrees, alignRight,
                style.Horizontal == CellHorizontalAlignment.Center, style.Vertical, padding);
            using (context.PushClip(bounds))
            using (context.PushTransform(
                       Matrix.CreateTranslation(-centreX, -centreY)
                       * Matrix.CreateRotation(-style.RotationDegrees * Math.PI / 180)
                       * Matrix.CreateTranslation(centreX, centreY)))
                context.DrawText(text, new Point(centreX - text.Width / 2, centreY - text.Height / 2));
            return;
        }

        if (_hashes.ShowsHashesWhenWide(presented, style, alignRight) && text.Width > bounds.Width - padding * 2)
        {
            var hash = Layout("#", brush, style.Font).Width;
            var count = _hashes.HashCount(bounds.Width - padding * 2, hash);
            var hashes = Layout(new string('#', count), brush, style.Font);

            using (context.PushClip(bounds))
                context.DrawText(hashes, new Point(bounds.Right - padding - hashes.Width, placement.Top(box, hashes.Height, style.Vertical, 1)));
            return;
        }

        var clip = viewport.Upright(bounds, spill ?? bounds);

        if (clip.Width > bounds.Width && style.Horizontal == CellHorizontalAlignment.Center)
            x = bounds.X + (bounds.Width - text.Width) / 2;

        var top = placement.Top(box, text.Height, style.Vertical, 1);

        top += style.Font.Script switch
        {
            CellScript.Superscript => -text.Height * 0.22,
            CellScript.Subscript => text.Height * 0.22,

            _ => 0,
        };

        using (context.PushClip(clip))
        {
            if (style.Font.Shadow)
            {
                var shadow = Layout(shown, services.Paints.Brush(ShadowInk), style.Font, read.RightToLeft);
                context.DrawText(shadow, new Point(x + ShadowOffset, top + ShadowOffset));
            }

            DrawAnnotated(context, text, shown, address, new Point(x, top));
            if (style.Font.Outline) viewport.DrawOutlinedText(context, text, new Point(x, top), brush);
            else context.DrawText(text, new Point(x, top));

            if (style.Font.DoubleUnderline)
            {
                var pen = new Pen(brush, 0.8);
                var baseline = top + text.Height - 1.5;

                context.DrawLine(pen, new Point(x, baseline), new Point(x + text.Width, baseline));
                context.DrawLine(pen, new Point(x, baseline + 2), new Point(x + text.Width, baseline + 2));
            }

            if (address is { } cell) DrawSpellingMarks(context, presented.Text, style, cell, bounds, new Rect(x, top, text.Width, text.Height), read.RightToLeft);
        }
    }

    private IBrush Ink(FormattedCell presented, CellStyle style, CellForeground ink, IReadOnlyList<Color> painted)
    {
        var chosen = services.Paints.Brush(presented.ColorName)
                     ?? (style.Font.ColorHex != CellFont.Default.ColorHex ? services.Paints.Brush(style.Font.ColorHex) : null);

        if ((chosen ?? ink.Brush) is not ISolidColorBrush wanted) return chosen ?? ink.Brush;

        var origin = chosen is null ? ink.Origin : CellInkOrigin.Chosen;
        var readable = services.Ink.Readable(wanted.Color, origin, theme.Sheet, painted);
        return readable == wanted.Color ? wanted : services.Paints.Brush(readable);
    }

    private void DrawAnnotated(DrawingContext context, FormattedText text, string shown, CellAddress? address, Point origin)
    {
        if (address is not { } cell || viewport.Sheet is not { } sheet) return;
        if (sheet.Comments.GetValueOrDefault(cell) is not { AnnotatedText: { } span }) return;
        if (services.AnnotatedSpans.Shown(sheet[cell].Value.ToString() ?? string.Empty, shown, span) is not { } mapped || mapped.Start >= shown.Length) return;
        if (text.SafeHighlight(origin, mapped.Start, Math.Min(mapped.Length, shown.Length - mapped.Start)) is not { } area) return;
        using (context.PushOpacity(AnnotatedOpacity))
            context.DrawGeometry(theme.Brush(PulseOffice.UI.Theming.Palette.Keys.Warning, Brushes.Transparent), null, area);
    }

    private void DrawSpellingMarks(
        DrawingContext context, string text, CellStyle style, CellAddress address, Rect bounds, Rect shown, bool rightToLeft)
    {
        if (options.Spelling is not { Enabled: true } spelling) return;
        if (viewport.Sheet is not { } sheet) return;

        var mistakes = spelling.MistakesIn(viewport.Engine.Workbook, sheet, address);
        if (mistakes.Count == 0) return;

        var pen = new Pen(theme.Brush(PulseOffice.UI.Theming.Palette.Keys.Danger, Brushes.Crimson), 1.2);

        foreach (var mistake in mistakes)
        {
            if (mistake.Word.Start < 0 || mistake.Word.End > text.Length || mistake.Word.Start > mistake.Word.End) continue;

            var before = Measure(text[..mistake.Word.Start], style.Font);
            var after = Measure(text[..mistake.Word.End], style.Font);
            var (start, end) = rightToLeft ? (shown.Right - after, shown.Right - before) : (shown.X + before, shown.X + after);

            DrawWave(context, pen, start, end, shown.Bottom - 1);
            options.SpellingSpans.Add(viewport.Upright(bounds, new Rect(start, shown.Y, Math.Max(end - start, 1), Math.Max(shown.Height, 1))), address, mistake.Word);
        }
    }

    private double Measure(string text, CellFont font) =>
        text.Length == 0 ? 0 : Layout(text, Brushes.Black, font).WidthIncludingTrailingWhitespace;

    private void DrawWave(DrawingContext context, Pen pen, double from, double to, double y)
    {
        const double step = 2;

        var up = true;

        for (var x = from; x < to; x += step)
        {
            var next = Math.Min(x + step, to);

            context.DrawLine(pen, new Point(x, up ? y : y - 2), new Point(next, up ? y - 2 : y));
            up = !up;
        }
    }

    public bool Fits(string text, CellStyle style, Rect bounds) =>
        Layout(text, services.Paints.Brush(ShadowInk), style.Font).Width <= bounds.Width - (3.0 + style.Indent * 8) * 2;

    private FormattedText Layout(string text, IBrush brush, CellFont font, bool rightToLeft = false) =>
        services.TextComposer.Compose(text, font, brush, rightToLeft);
}
