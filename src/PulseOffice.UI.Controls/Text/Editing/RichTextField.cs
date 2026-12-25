using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using PulseOffice.Text.Rich;
using PulseOffice.UI.Controls.Text.Rich;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Text.Editing;

public sealed record RichTextFieldServices(
    ITextFrameComposer Composer,
    IRichTextFramePainter Painter,
    ITextCaretGeometry Caret,
    IPlainTextPositions Positions,
    InlineEditingServices Editing,
    ICaretWord Words,
    ITextEditSplice Splice,
    ITextEditingFocus Focus);

public sealed record RichTextFieldProbe(RichText Text, int Start, int End)
{
    public const string Character = "x";
}

public sealed class RichTextField : Decorator
{
    private readonly RichTextFieldServices _services;
    private readonly InlineTextEditor _editor;
    private readonly TextBlock _placeholder;
    private RichText _text = RichText.Empty(PlaceholderRole.Body);
    private ITextTheme? _theme;
    private ComposedTextFrame? _frame;
    private bool _targeted;
    private PendingFormat? _pending;
    private (int Start, int End) _kept;
    private bool _leaving;

    public RichTextField(RichTextFieldServices services, double pixelsPerPoint)
    {
        this.KeepsLeftToRight();
        _services = services ?? throw new ArgumentNullException(nameof(services));
        PixelsPerPoint = pixelsPerPoint;
        Box = new TextBox { AcceptsReturn = true, AcceptsTab = false, TextWrapping = TextWrapping.Wrap, ContextFlyout = null, IsUndoEnabled = false };
        _editor = new InlineTextEditor(Box, services.Caret, services.Positions, services.Editing.Navigation, services.Editing.Preedit, services.Words);
        _placeholder = new TextBlock { TextWrapping = TextWrapping.Wrap, IsHitTestVisible = false }
            .Themed(TextBlock.ForegroundProperty, PulseOffice.UI.Theming.Palette.Keys.TextSecondary);
        Child = new Panel { Children = { _placeholder, _editor } };
        Box.TextChanged += (_, _) =>
        {
            ApplyPending();
            Recompose();
        };
        Box.PropertyChanged += (_, change) =>
        {
            if (change.Property == TextBox.TextProperty) ApplyPending();
            if (change.Property == Avalonia.Input.InputElement.IsKeyboardFocusWithinProperty) Leaving(!Box.IsKeyboardFocusWithin);
            if ((change.Property == TextBox.SelectionStartProperty || change.Property == TextBox.SelectionEndProperty) && !_leaving)
                _kept = Live;
            if ((change.Property == TextBox.SelectionStartProperty || change.Property == TextBox.SelectionEndProperty)
                && _pending is { } pending && Box.Text == pending.Before && Selection != (pending.Caret, pending.Caret)) _pending = null;
        };
        Box.GotFocus += (_, _) => _targeted = true;
        Box.LostFocus += (_, _) => Avalonia.Threading.Dispatcher.UIThread.Post(Untarget, Avalonia.Threading.DispatcherPriority.Input);
        _editor.PreeditChanged += (_, _) => Recompose();
    }

    public TextBox Box { get; }

    private TopLevel? _focusScope;

    private void Untarget()
    {
        if (!_targeted || Box.IsKeyboardFocusWithin || _services.Focus.KeepsEditing(this)) return;
        _targeted = false;
        _pending = null;
    }

    private void OnScopeGotFocus(object? sender, Avalonia.Input.FocusChangedEventArgs e) => Untarget();

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _focusScope = TopLevel.GetTopLevel(this);
        _focusScope?.AddHandler(Avalonia.Input.InputElement.GotFocusEvent, OnScopeGotFocus, Avalonia.Interactivity.RoutingStrategies.Bubble, true);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _focusScope?.RemoveHandler(Avalonia.Input.InputElement.GotFocusEvent, OnScopeGotFocus);
        _focusScope = null;
        base.OnDetachedFromVisualTree(e);
    }

    public double PixelsPerPoint { get; }

    public string? Placeholder
    {
        get => _placeholder.Text;
        set => _placeholder.Text = value;
    }

    public RichText Text => _services.Splice.Apply(_text, Box.Text ?? string.Empty);

    public bool IsActive => Box.IsKeyboardFocusWithin || (_targeted && TopLevel.GetTopLevel(this) is not null);

    public RichTextFieldProbe? PendingProbe()
    {
        if (_pending is not { } pending || (Box.Text ?? string.Empty) != pending.Before) return null;
        var probed = _services.Splice.Apply(_text, pending.Before.Insert(pending.Caret, RichTextFieldProbe.Character));
        return new RichTextFieldProbe(pending.Transform(probed, (pending.Caret, pending.Caret + 1)), pending.Caret, pending.Caret + 1);
    }

    private (int Start, int End) Live => (Math.Min(Box.SelectionStart, Box.SelectionEnd), Math.Max(Box.SelectionStart, Box.SelectionEnd));

    private void Leaving(bool leaving)
    {
        _leaving = leaving;
        if (leaving) Avalonia.Threading.Dispatcher.UIThread.Post(() => _leaving = false, Avalonia.Threading.DispatcherPriority.Input);
    }

    public (int Start, int End) Selection => Box.IsKeyboardFocusWithin
        ? Live
        : (Math.Min(_kept.Start, Box.Text?.Length ?? 0), Math.Min(_kept.End, Box.Text?.Length ?? 0));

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
        if (start == end && transform(Text, (start, end)) is var atCaret && SameRuns(atCaret, Text) && !SameParagraphs(atCaret, Text))
        {
            Formatted(atCaret, start, end, plain);
            return;
        }
        (int Start, int End) range = start == end ? _services.Words.Around(plain, start) : (start, end);
        if (range.Start == range.End)
        {
            _pending = _pending is { } previous && previous.Caret == start && previous.Before == plain
                ? previous with { Transform = (text, span) => transform(previous.Transform(text, span), span) }
                : new PendingFormat(start, plain, transform);
            Box.Focus();
            return;
        }
        Formatted(transform(Text, range), start, end, plain);
    }

    private bool SameRuns(RichText a, RichText b) =>
        a.Paragraphs.Count == b.Paragraphs.Count
        && a.Paragraphs.Zip(b.Paragraphs).All(pair => pair.First.EffectiveRuns().SequenceEqual(pair.Second.EffectiveRuns()));

    private bool SameParagraphs(RichText a, RichText b) =>
        a.Paragraphs.Count == b.Paragraphs.Count
        && a.Paragraphs.Zip(b.Paragraphs).All(pair => pair.First with { Runs = Array.Empty<TextRun>() } == pair.Second with { Runs = Array.Empty<TextRun>() });

    private void Formatted(RichText text, int start, int end, string plain)
    {
        _pending = null;
        _text = text;
        var formatted = _text.PlainText;
        if (formatted != plain) Box.Text = formatted;
        Box.SelectionStart = Math.Min(start, formatted.Length);
        Box.SelectionEnd = Math.Min(end, formatted.Length);
        Box.Focus();
        Recompose();
    }

    private void ApplyPending()
    {
        if (_pending is not { } pending) return;
        var after = Box.Text ?? string.Empty;
        if (after == pending.Before) return;
        _pending = null;
        var grown = after.Length - pending.Before.Length;
        if (grown <= 0 || pending.Caret > pending.Before.Length
            || !after.StartsWith(pending.Before[..pending.Caret], StringComparison.Ordinal)
            || !after.EndsWith(pending.Before[pending.Caret..], StringComparison.Ordinal)) return;
        _text = pending.Transform(Text, (pending.Caret, pending.Caret + grown));
    }

    public void FocusKeepingSelection()
    {
        var (start, end) = Selection;
        Focus(start, end);
    }

    public void Focus(int start, int end)
    {
        var length = Box.Text?.Length ?? 0;
        Box.Focus();
        Box.SelectionStart = Math.Clamp(start, 0, length);
        Box.SelectionEnd = Math.Clamp(end, 0, length);
    }

    private ITextTheme TextTheme() => new InkTextTheme(_theme, Ink(), string.Empty);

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

    private sealed record PendingFormat(int Caret, string Before, Func<RichText, (int Start, int End)?, RichText> Transform);
}
