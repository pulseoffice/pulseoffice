using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using PulseOffice.Text.Rich;
using PulseOffice.UI.Controls.Theming;

namespace PulseOffice.UI.Controls.Text.Rich;

public sealed class RichTextDisplay(ITextFrameComposer composer, IRichTextFramePainter painter) : PictureSurface
{
    private RichText _text = RichText.Empty(PlaceholderRole.Body);
    private ITextTheme? _theme;
    private double _pixelsPerPoint = 1;

    public RichTextDisplay(ITextFrameComposer composer) : this(composer, new RichTextFramePainter(composer))
    {
    }

    public RichText Text => _text;

    public void Show(RichText text, ITextTheme theme, double pixelsPerPoint)
    {
        _text = text ?? throw new ArgumentNullException(nameof(text));
        _theme = theme ?? throw new ArgumentNullException(nameof(theme));
        _pixelsPerPoint = pixelsPerPoint;
        InvalidateMeasure();
        InvalidateVisual();
    }

    private double Scale => _pixelsPerPoint / ParagraphTypesetter.PointToTwip;

    protected override Size MeasureOverride(Size availableSize)
    {
        var width = double.IsFinite(availableSize.Width) ? availableSize.Width : 400;
        if (_theme is null) return new Size(width, 0);
        var frame = composer.Compose(_text, new Rect(0, 0, width, 1), _theme, default(TextFields), Scale);
        var bottom = frame.Lines.Count == 0 ? 0 : frame.Tops[^1] + frame.Lines[^1].Advance + _text.Frame.Insets.Bottom * _pixelsPerPoint;
        return new Size(width, Math.Ceiling(bottom));
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        if (_theme is null) return;
        painter.Paint(new RichTextScene(context, new Rect(Bounds.Size), Scale, _theme, default(TextFields)), _text);
    }
}
