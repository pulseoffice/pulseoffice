using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using PulseOffice.Text.Rich;
using PulseOffice.UI.Controls.Text.Rich;
using PulseOffice.UI.Controls.Theming;

namespace PulseOffice.UI.Controls.Text.Editing;

public sealed record RichTextFieldServices(
    ITextFrameComposer Composer,
    IRichTextFramePainter Painter,
    ITextCaretGeometry Caret,
    IPlainTextPositions Positions,
    InlineEditingServices Editing,
    ICaretWord Words,
    ITextEditSplice Splice);

public sealed class RichTextField : Decorator
{
    private readonly RichTextFieldServices _services;
    private readonly InlineTextEditor _editor;
    private readonly TextBlock _placeholder;
    private RichText _text = RichText.Empty(PlaceholderRole.Body);
    private ITextTheme? _theme;
    private ComposedTextFrame? _frame;

    public RichTextField(RichTextFieldServices services, double pixelsPerPoint)
    {
        _services = services ?? throw new ArgumentNullException(nameof(services));
        PixelsPerPoint = pixelsPerPoint;
        Box = new TextBox { AcceptsReturn = true, AcceptsTab = false, TextWrapping = TextWrapping.Wrap, ContextFlyout = null };
        _editor = new InlineTextEditor(Box, services.Caret, services.Positions, services.Editing.Navigation, services.Editing.Preedit, services.Words);
        _placeholder = new TextBlock { TextWrapping = TextWrapping.Wrap, IsHitTestVisible = false }
            .Themed(TextBlock.ForegroundProperty, PulseOffice.UI.Theming.Palette.Keys.TextSecondary);
        Child = new Panel { Children = { _placeholder, _editor } };
        Box.TextChanged += (_, _) => Recompose();
        _editor.PreeditChanged += (_, _) => Recompose();
    }

    public TextBox Box { get; }

    public double PixelsPerPoint { get; }

    public string? Placeholder
    {
        get => _placeholder.Text;
        set => _placeholder.Text = value;
    }

    public RichText Text => _services.Splice.Apply(_text, Box.Text ?? string.Empty);

    public bool IsActive => Box.IsKeyboardFocusWithin;

    public (int Start, int End) Selection => (Math.Min(Box.SelectionStart, Box.SelectionEnd), Math.Max(Box.SelectionStart, Box.SelectionEnd));

    public void Load(RichText text, ITextTheme theme)
    {
        _text = text ?? throw new ArgumentNullException(nameof(text));
        _theme = theme ?? throw new ArgumentNullException(nameof(theme));
        var plain = text.PlainText;
        if (Box.Text != plain) Box.Text = plain;
        Recompose();
    }

    public void Format(Func<RichText, (int Start, int End)?, RichText> transform)
    {
        ArgumentNullException.ThrowIfNull(transform);
        var (start, end) = Selection;
        var plain = Box.Text ?? string.Empty;
        var range = start == end ? _services.Words.Around(plain, start) : (start, end);
        _text = transform(Text, range);
        var formatted = _text.PlainText;
        if (formatted != plain) Box.Text = formatted;
        Box.SelectionStart = Math.Min(start, formatted.Length);
        Box.SelectionEnd = Math.Min(end, formatted.Length);
        Recompose();
    }

    public void Focus(int start, int end)
    {
        var length = Box.Text?.Length ?? 0;
        Box.Focus();
        Box.SelectionStart = Math.Clamp(start, 0, length);
        Box.SelectionEnd = Math.Clamp(end, 0, length);
    }

    private ITextTheme TextTheme() => new InkTheme(_theme, Ink(), string.Empty);

    private uint Ink() => Box.Foreground is ISolidColorBrush brush ? brush.Color.ToUInt32() : _editor.CaretBrush is ISolidColorBrush caret ? caret.Color.ToUInt32() : 0xFF000000;

    private double Scale => PixelsPerPoint / ParagraphTypesetter.PointToTwip;

    private void Recompose()
    {
        _placeholder.IsVisible = string.IsNullOrEmpty(Box.Text) && !_editor.IsComposing;
        InvalidateMeasure();
        InvalidateVisual();
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        _placeholder.Measure(availableSize);
        var width = double.IsFinite(availableSize.Width) ? availableSize.Width : 400;
        var text = Shown();
        var first = _services.Composer.Compose(text, new Rect(0, 0, width, Math.Max(1, MinHeight)), TextTheme(), default(TextFields), Scale);
        var bottom = first.Lines.Count == 0 ? 0 : first.Tops[^1] + first.Lines[^1].Advance + text.Frame.Insets.Bottom * PixelsPerPoint;
        var height = Math.Max(Math.Max(MinHeight, _placeholder.DesiredSize.Height), Math.Ceiling(bottom));
        _frame = height > Math.Max(1, MinHeight)
            ? _services.Composer.Compose(text, new Rect(0, 0, width, height), TextTheme(), default(TextFields), Scale)
            : first;
        Child?.Measure(new Size(width, height));
        return new Size(width, height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        if (_frame is { } frame)
        {
            _editor.Update(frame, new Rect(finalSize));
            _editor.CaretBrush = Box.Foreground ?? _editor.CaretBrush;
            if (this.TryFindResource(PulseOffice.UI.Theming.AccentService.AccentSubtleKey, ActualThemeVariant, out var subtle) && subtle is IBrush selection)
                _editor.SelectionBrush = selection;
        }
        Child?.Arrange(new Rect(finalSize));
        return finalSize;
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        if (_editor.IsComposing) return;
        _services.Painter.Paint(new RichTextScene(context, new Rect(Bounds.Size), Scale, TextTheme(), default(TextFields)), Shown());
    }

    private RichText Shown() => _services.Splice.Apply(_text, _editor.IsComposing ? _editor.DisplayText : Box.Text ?? string.Empty);

    private sealed class InkTheme(ITextTheme? inner, uint ink, string font) : ITextTheme
    {
        public uint Resolve(ColorRole role) => role is ColorRole.Text or ColorRole.Text2 || inner is null ? ink : inner.Resolve(role);

        public string MajorFont => inner?.MajorFont ?? font;

        public string MinorFont => inner?.MinorFont ?? font;
    }
}
