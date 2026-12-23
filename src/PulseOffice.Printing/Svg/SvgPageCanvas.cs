using System.Globalization;
using System.Net;
using System.Text;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Foundation.Units;

namespace PulseOffice.Printing.Svg;

public sealed class SvgPageCanvas(DocumentSize pageSize, IPrintTextMeasure measure, IArcFlattener flattener, IPageImagePng png, ITextDecorationPainter decorations) : IPageCanvas
{
    private readonly StringBuilder _body = new();
    private readonly StringBuilder _definitions = new();
    private readonly PathReplay _replay = new();
    private int _nextId;

    public string IdPrefix { get; init; } = "p";

    public DocumentSize PageSize => pageSize;

    public Twip MeasureText(string text, PrintFont font) => measure.Measure(text, font);

    public string Fragment()
    {
        var width = Number(pageSize.Width.ToPoints());
        var height = Number(pageSize.Height.ToPoints());
        var svg = new StringBuilder();
        svg.Append(CultureInfo.InvariantCulture,
            $"<svg xmlns=\"http://www.w3.org/2000/svg\" xmlns:xlink=\"http://www.w3.org/1999/xlink\" viewBox=\"0 0 {width} {height}\" width=\"{width}pt\" height=\"{height}pt\">");
        if (_definitions.Length > 0) svg.Append("<defs>").Append(_definitions).Append("</defs>");
        svg.Append(_body).Append("</svg>");
        return svg.ToString();
    }

    public string Document() => "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n" + Fragment() + "\n";

    public void FillRectangle(DocumentRect rect, PrintColor color)
    {
        if (rect.IsEmpty) return;
        _body.Append(CultureInfo.InvariantCulture,
            $"<rect x=\"{Points(rect.Left)}\" y=\"{Points(rect.Top)}\" width=\"{Points(rect.Width)}\" height=\"{Points(rect.Height)}\" fill=\"{Hex(color)}\"/>");
    }

    public void DrawLine(DocumentPoint from, DocumentPoint to, PrintColor color, Twip thickness) =>
        _body.Append(CultureInfo.InvariantCulture,
            $"<line x1=\"{Points(from.X)}\" y1=\"{Points(from.Y)}\" x2=\"{Points(to.X)}\" y2=\"{Points(to.Y)}\" stroke=\"{Hex(color)}\" stroke-width=\"{Points(thickness)}\"/>");

    public void DrawText(string text, DocumentRect bounds, PrintFont font, PrintColor color, TextAlignment alignment = TextAlignment.Left, TextBaseline baseline = TextBaseline.Middle)
    {
        ArgumentNullException.ThrowIfNull(font);
        if (string.IsNullOrEmpty(text) || bounds.IsEmpty || !(font.SizePoints > 0)) return;
        var (x, anchor) = alignment switch
        {
            TextAlignment.Center => ((bounds.Left.ToPoints() + bounds.Right.ToPoints()) / 2, "middle"),
            TextAlignment.Right => (bounds.Right.ToPoints(), "end"),
            _ => (bounds.Left.ToPoints(), "start"),
        };
        var y = baseline switch
        {
            TextBaseline.Top => bounds.Top.ToPoints() + font.SizePoints * 0.8,
            TextBaseline.Bottom => bounds.Bottom.ToPoints() - font.SizePoints * 0.2,
            _ => bounds.Top.ToPoints() + (bounds.Height.ToPoints() + font.SizePoints * 0.7) / 2,
        };
        _body.Append(CultureInfo.InvariantCulture, $"<text x=\"{Number(x)}\" y=\"{Number(y)}\"");
        if (anchor != "start") _body.Append(CultureInfo.InvariantCulture, $" text-anchor=\"{anchor}\"");
        AppendFont(font, color);
        _body.Append('>').Append(Escape(text)).Append("</text>");
        if (font.IsDecorated)
        {
            var width = measure.Measure(text, font).ToPoints();
            var left = anchor switch { "middle" => x - width / 2, "end" => x - width, _ => x };
            decorations.Paint(this, new PrintTextSpan(left, y, width, font, color));
        }
    }

    public void DrawGlyphs(PrintGlyphRun run)
    {
        ArgumentNullException.ThrowIfNull(run);
        if (string.IsNullOrEmpty(run.Text)) return;
        var positions = new StringBuilder();
        var left = run.X;
        for (var index = 0; index < run.Text.Length;)
        {
            var length = char.IsSurrogatePair(run.Text, index) ? 2 : 1;
            if (positions.Length > 0) positions.Append(' ');
            positions.Append(Number(left));
            left += run.Advance(index, length);
            index += length;
        }
        _body.Append(CultureInfo.InvariantCulture, $"<text x=\"{positions}\" y=\"{Number(run.Baseline)}\" xml:space=\"preserve\"");
        var transform = GlyphTransform(run);
        if (transform.Length > 0) _body.Append(" transform=\"").Append(transform).Append('"');
        AppendFont(run.Font.Undecorated, run.Color);
        _body.Append('>').Append(Escape(run.Text)).Append("</text>");
        if (run.Font.IsDecorated) decorations.Paint(this, new PrintTextSpan(run.X, run.Baseline, left - run.X, run.Font, run.Color));
    }

    public void DrawPath(PrintPath path)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (path.Bounds.IsEmpty || (path.Fill is null && path.Gradient is null && path.Stroke is null)) return;
        var width = path.Bounds.Width.ToPoints();
        var height = path.Bounds.Height.ToPoints();
        var data = PathData(flattener.Flatten(path.Outline).Scaled(width, height));
        if (data.Length == 0) return;
        var transform = PathTransform(path, width, height);

        if (path.Shadow is { } shadow)
            _body.Append(CultureInfo.InvariantCulture,
                $"<g transform=\"translate({Points(path.ShadowOffsetX)} {Points(path.ShadowOffsetY)})\"><path transform=\"{transform}\" d=\"{data}\" fill=\"{Hex(shadow)}\" fill-opacity=\"{Number(path.ShadowOpacity)}\"/></g>");

        var fill = path.Fill is { } color ? Hex(color) : path.Gradient is { } gradient ? $"url(#{Gradient(gradient)})" : "none";
        _body.Append(CultureInfo.InvariantCulture, $"<path transform=\"{transform}\" d=\"{data}\" fill=\"{fill}\"");
        if (path.FillOpacity < 1) _body.Append(CultureInfo.InvariantCulture, $" fill-opacity=\"{Number(path.FillOpacity)}\"");
        if (path.Stroke is { } stroke)
        {
            _body.Append(CultureInfo.InvariantCulture, $" stroke=\"{Hex(stroke)}\" stroke-width=\"{Points(path.StrokeWidth)}\"");
            if (path.StrokeOpacity < 1) _body.Append(CultureInfo.InvariantCulture, $" stroke-opacity=\"{Number(path.StrokeOpacity)}\"");
        }
        _body.Append("/>");
    }

    public void DrawImage(PageImage image, DocumentRect bounds)
    {
        ArgumentNullException.ThrowIfNull(image);
        if (bounds.IsEmpty || image.Width <= 0 || image.Height <= 0) return;
        var source = image.Source is { MediaType: "image/png" or "image/jpeg" or "image/gif" or "image/svg+xml" } original
            ? $"data:{original.MediaType};base64,{Convert.ToBase64String(original.Data.Span)}"
            : $"data:image/png;base64,{Convert.ToBase64String(png.Encode(image))}";
        _body.Append(CultureInfo.InvariantCulture,
            $"<image x=\"{Points(bounds.Left)}\" y=\"{Points(bounds.Top)}\" width=\"{Points(bounds.Width)}\" height=\"{Points(bounds.Height)}\" preserveAspectRatio=\"none\" xlink:href=\"{source}\"/>");
    }

    public IDisposable Clip(DocumentRect area)
    {
        var id = NewId("c");
        _definitions.Append(CultureInfo.InvariantCulture,
            $"<clipPath id=\"{id}\"><rect x=\"{Points(area.Left)}\" y=\"{Points(area.Top)}\" width=\"{Points(area.Width)}\" height=\"{Points(area.Height)}\"/></clipPath>");
        _body.Append(CultureInfo.InvariantCulture, $"<g clip-path=\"url(#{id})\">");
        return new PageClipScope(() => _body.Append("</g>"));
    }

    public void MarkLink(DocumentRect area, string target)
    {
        if (area.IsEmpty || string.IsNullOrEmpty(target)) return;
        _body.Append(CultureInfo.InvariantCulture,
            $"<a xlink:href=\"{Escape(target)}\"><rect x=\"{Points(area.Left)}\" y=\"{Points(area.Top)}\" width=\"{Points(area.Width)}\" height=\"{Points(area.Height)}\" fill=\"transparent\"/></a>");
    }

    private void AppendFont(PrintFont font, PrintColor color)
    {
        _body.Append(CultureInfo.InvariantCulture, $" font-family=\"{Escape(font.Family)}\" font-size=\"{Number(font.SizePoints)}\" fill=\"{Hex(color)}\"");
        if (font.Bold) _body.Append(" font-weight=\"bold\"");
        if (font.Italic) _body.Append(" font-style=\"italic\"");
    }

    private string GlyphTransform(PrintGlyphRun run)
    {
        var parts = new List<string>();
        var x = Number(run.X);
        var y = Number(run.Baseline);
        if (Math.Abs(run.RotationDegrees) > 0.001) parts.Add($"rotate({Number(run.RotationDegrees)} {x} {y})");
        if (Math.Abs(run.HorizontalScale - 1) > 0.001)
            parts.Add($"translate({x} {y}) scale({Number(run.HorizontalScale)} 1) translate({Number(-run.X)} {Number(-run.Baseline)})");
        return string.Join(' ', parts);
    }

    private string PathTransform(PrintPath path, double width, double height)
    {
        var transform = new StringBuilder();
        transform.Append(CultureInfo.InvariantCulture, $"translate({Points(path.Bounds.Left)} {Points(path.Bounds.Top)})");
        var centre = $"{Number(width / 2)} {Number(height / 2)}";
        if (Math.Abs(path.RotationDegrees) > 0.001)
            transform.Append(CultureInfo.InvariantCulture, $" rotate({Number(path.RotationDegrees)} {centre})");
        if (path.FlipHorizontal || path.FlipVertical)
            transform.Append(CultureInfo.InvariantCulture,
                $" translate({centre}) scale({(path.FlipHorizontal ? -1 : 1)} {(path.FlipVertical ? -1 : 1)}) translate({Number(-width / 2)} {Number(-height / 2)})");
        return transform.ToString();
    }

    private string Gradient(PrintGradient gradient)
    {
        var id = NewId("g");
        var stops = $"<stop offset=\"0\" stop-color=\"{Hex(gradient.From)}\"/><stop offset=\"1\" stop-color=\"{Hex(gradient.To)}\"/>";
        if (gradient.Radial)
        {
            _definitions.Append(CultureInfo.InvariantCulture, $"<radialGradient id=\"{id}\">{stops}</radialGradient>");
            return id;
        }
        var radians = gradient.AngleDegrees * Math.PI / 180;
        var dx = Math.Cos(radians) / 2;
        var dy = Math.Sin(radians) / 2;
        _definitions.Append(CultureInfo.InvariantCulture,
            $"<linearGradient id=\"{id}\" x1=\"{Number(0.5 - dx)}\" y1=\"{Number(0.5 - dy)}\" x2=\"{Number(0.5 + dx)}\" y2=\"{Number(0.5 + dy)}\">{stops}</linearGradient>");
        return id;
    }

    private string PathData(ShapeOutline outline)
    {
        var sink = new SvgPathSink();
        _replay.Replay(outline, sink);
        return sink.Data.ToString().Trim();
    }

    private string NewId(string kind) => $"{IdPrefix}{kind}{_nextId++}";

    private static string Points(Twip value) => Number(value.ToPoints());

    private static string Number(double value) => double.IsFinite(value) ? Math.Round(value, 3).ToString(CultureInfo.InvariantCulture) : "0";

    private static string Hex(PrintColor color) => $"#{color.R:X2}{color.G:X2}{color.B:X2}";

    private static string Escape(string text) => WebUtility.HtmlEncode(text);

    private sealed class SvgPathSink : PathSink
    {
        public StringBuilder Data { get; } = new();

        public override void MoveTo(ShapePoint to) => Data.Append(CultureInfo.InvariantCulture, $"M{Number(to.X)} {Number(to.Y)} ");

        public override void LineTo(ShapePoint to) => Data.Append(CultureInfo.InvariantCulture, $"L{Number(to.X)} {Number(to.Y)} ");

        public override void CubicTo(ShapePoint first, ShapePoint second, ShapePoint to) =>
            Data.Append(CultureInfo.InvariantCulture, $"C{Number(first.X)} {Number(first.Y)} {Number(second.X)} {Number(second.Y)} {Number(to.X)} {Number(to.Y)} ");

        public override void ArcTo(ShapePoint from, ArcSegment arc)
        {
        }

        public override void Close() => Data.Append("Z ");
    }
}
