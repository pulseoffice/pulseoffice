using PulseOffice.UI.Embedding;
using Avalonia;
using Avalonia.Media;
using PulseOffice.Localization;
using PulseOffice.Presentations;
using PulseOffice.Text.Rich;
using PulseOffice.UI.Controls.Text.Rich;

namespace PulseOffice.Presentations.UI.Rendering;

public sealed record SlideScene(
    DrawingContext Context, Rect Bounds, double Scale, Theme Theme, SlidePalette Palette, TextFields Fields)
{
    public PulseOffice.UI.Controls.Shapes.ShapeSurroundings Backdrop { get; init; } = new();
}

public sealed class MediaElementPainter(PulseOffice.UI.Controls.Shapes.IDrawingObjectRenderer objects, PulseOffice.Drawing.Assets.ImageHeader header)
{
    private readonly IBrush _screen = new Avalonia.Media.Immutable.ImmutableSolidColorBrush(Color.FromArgb(255, 24, 24, 28));
    private readonly IBrush _glyph = new Avalonia.Media.Immutable.ImmutableSolidColorBrush(Color.FromArgb(235, 245, 245, 250));
    private readonly System.Runtime.CompilerServices.ConditionalWeakTable<byte[], PulseOffice.Drawing.Assets.RasterImageObject> _posters = [];

    public void Paint(SlideScene scene, MediaElement media)
    {
        var (context, bounds) = (scene.Context, scene.Bounds);
        if (media.Kind == MediaKind.Video && Poster(media) is { } poster && objects.CanRender(poster))
        {
            objects.Render(context, poster, bounds);
            if (scene.Palette.Placeholder.A > 0) Badge(context, bounds);
            return;
        }
        context.FillRectangle(_screen, bounds);
        context.DrawRectangle(null, new Avalonia.Media.Immutable.ImmutablePen(scene.Palette.Border.ToUInt32(), 1), bounds);

        var side = Math.Min(bounds.Width, bounds.Height) * 0.32;
        var centre = bounds.Center;
        var glyph = _glyph;

        if (media.Kind == MediaKind.Video)
        {
            var geometry = new StreamGeometry();
            using (var figure = geometry.Open())
            {
                figure.BeginFigure(new Point(centre.X - side * 0.5, centre.Y - side * 0.6), true);
                figure.LineTo(new Point(centre.X - side * 0.5, centre.Y + side * 0.6));
                figure.LineTo(new Point(centre.X + side * 0.7, centre.Y));
                figure.EndFigure(true);
            }
            context.DrawGeometry(glyph, null, geometry);
            return;
        }

        context.FillRectangle(glyph, new Rect(centre.X - side * 0.15, centre.Y - side * 0.7, side * 0.3, side * 1.1));
        context.DrawEllipse(glyph, null, new Point(centre.X - side * 0.3, centre.Y + side * 0.4), side * 0.35, side * 0.28);
    }

    private PulseOffice.Drawing.Assets.RasterImageObject? Poster(MediaElement media)
    {
        if (media.PosterData is not { Length: > 0 } data || header.MediaType(data) is not { } type) return null;
        return _posters.GetValue(data, bytes => new PulseOffice.Drawing.Assets.RasterImageObject
        {
            Id = media.Id + "-poster",
            Data = bytes,
            MediaType = type,
        });
    }

    private void Badge(DrawingContext context, Rect bounds)
    {
        var side = Math.Clamp(Math.Min(bounds.Width, bounds.Height) * 0.18, 8, 48);
        var centre = new Point(bounds.Left + side * 0.9, bounds.Bottom - side * 0.9);
        using (context.PushOpacity(0.65)) context.DrawEllipse(_screen, null, centre, side * 0.6, side * 0.6);
        var geometry = new StreamGeometry();
        using (var figure = geometry.Open())
        {
            figure.BeginFigure(new Point(centre.X - side * 0.2, centre.Y - side * 0.3), true);
            figure.LineTo(new Point(centre.X - side * 0.2, centre.Y + side * 0.3));
            figure.LineTo(new Point(centre.X + side * 0.32, centre.Y));
            figure.EndFigure(true);
        }
        context.DrawGeometry(_glyph, null, geometry);
    }
}

public sealed class TextElementPainter(ITextCatalog texts, IRichTextFramePainter frames)
{
    private readonly TextFrameGeometry _geometry = new();

    public TextElementPainter(ITextCatalog texts, IListLabels labels)
        : this(texts, new RichTextFramePainter(new TextFrameComposer(labels)))
    {
    }

    public void Paint(SlideScene scene, TextElement element)
    {
        var frame = element.Text.Frame;
        if (element.Text.IsEmpty)
        {
            if (scene.Palette.Live?.Id != element.Id) PaintPrompt(scene, element, _geometry.Area(scene.Bounds, frame, scene.Scale), frame);
            return;
        }

        frames.Paint(new RichTextScene(scene.Context, scene.Bounds, scene.Scale, scene.Theme, scene.Fields, Proofed(scene.Palette.Proofing, element)) { Painted = scene.Palette.Painted, Found = scene.Palette.Found, FoundFill = scene.Palette.FoundFill }, element.Text);
    }

    private Func<TextParagraph, IReadOnlyList<PulseOffice.Text.Spelling.WordSpan>>? Proofed(Func<string, TextParagraph, IReadOnlyList<PulseOffice.Text.Spelling.WordSpan>>? proofing, TextElement element) =>
        proofing is null ? null : paragraph => proofing(DeckSpellingScopes.Of(element.Id, Index(element, paragraph)), paragraph);

    private int Index(TextElement element, TextParagraph paragraph)
    {
        var paragraphs = element.Text.Paragraphs;
        for (var index = 0; index < paragraphs.Count; index++)
            if (ReferenceEquals(paragraphs[index], paragraph)) return index;
        for (var index = 0; index < paragraphs.Count; index++)
            if (paragraphs[index].Text == paragraph.Text) return index;
        return -1;
    }

    private void PaintPrompt(SlideScene scene, TextElement element, TextFrameArea area, TextFrame frame)
    {
        var paragraph = element.Text.Paragraphs.Count > 0 ? element.Text.Paragraphs[0] : new TextParagraph(string.Empty);
        var typesetter = new ParagraphTypesetter(scene.Theme, scene.Scale);
        var formatted = typesetter.Typeset(element.Prompt ?? PromptFor(element.Text.Role), paragraph, scene.Palette.Placeholder, area.Inner.Width, System.Globalization.CultureInfo.CurrentUICulture);
        var free = area.Inner.Height - formatted.Height;
        var y = area.Inner.Y + frame.Anchor switch
        {
            TextAnchor.Middle or TextAnchor.Justified => free / 2,
            TextAnchor.Bottom => free,
            _ => 0,
        };
        scene.Context.DrawText(formatted, new Point(area.Inner.X, y));
        if (element.Text.Role == PlaceholderRole.Picture) PaintPictureIcon(scene, area.Inner);
    }

    private void PaintPictureIcon(SlideScene scene, Rect inner)
    {
        var side = Math.Min(inner.Width, inner.Height) * 0.28;
        if (side < 6) return;
        var centre = inner.Center;
        var box = new Rect(centre.X - side / 2, centre.Y - side * 0.38, side, side * 0.76);
        var pen = new Pen(new SolidColorBrush(scene.Palette.Placeholder), Math.Max(1, side * 0.05));
        scene.Context.DrawRectangle(null, pen, box);
        scene.Context.DrawEllipse(null, pen, new Point(box.X + box.Width * 0.72, box.Y + box.Height * 0.3), side * 0.08, side * 0.08);
        var hills = new StreamGeometry();
        using (var figure = hills.Open())
        {
            figure.BeginFigure(new Point(box.X + box.Width * 0.08, box.Bottom - box.Height * 0.1), false);
            figure.LineTo(new Point(box.X + box.Width * 0.38, box.Y + box.Height * 0.42));
            figure.LineTo(new Point(box.X + box.Width * 0.6, box.Y + box.Height * 0.68));
            figure.LineTo(new Point(box.X + box.Width * 0.74, box.Y + box.Height * 0.54));
            figure.LineTo(new Point(box.Right - box.Width * 0.08, box.Bottom - box.Height * 0.1));
            figure.EndFigure(false);
        }
        scene.Context.DrawGeometry(null, pen, hills);
    }

    private string PromptFor(PlaceholderRole role) => role switch
    {
        PlaceholderRole.Title => texts["deck.placeholder.title"],
        PlaceholderRole.Subtitle => texts["deck.placeholder.subtitle"],
        PlaceholderRole.Body => texts["deck.placeholder.body"],
        PlaceholderRole.Text => texts["deck.placeholder.text"],
        PlaceholderRole.Picture => texts["deck.placeholder.picture"],
        _ => string.Empty,
    };
}

public sealed class ElementPaintVisitor(
    SlideScene scene, TextElementPainter text, MediaElementPainter media, IContentPainter content)
    : ISlideElementVisitor<bool>
{
    public bool VisitText(TextElement element)
    {
        if (element.Backdrop is { } backdrop && backdrop.AsDrawing(element.Id) is var shape && content.CanPaint(shape))
            content.Paint(scene.Context, shape, scene.Bounds, scene.Scale * PulseOffice.Foundation.Units.Twip.PerPoint, scene.Backdrop);
        text.Paint(scene, element);
        return true;
    }

    public bool VisitObject(ObjectElement element)
    {
        if (!content.CanPaint(element.Content)) return false;
        content.Paint(scene.Context, element.Content, scene.Bounds, scene.Scale * PulseOffice.Foundation.Units.Twip.PerPoint, scene.Backdrop);
        return true;
    }

    public bool VisitMedia(MediaElement element)
    {
        media.Paint(scene, element);
        return true;
    }
}
