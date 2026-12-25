using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Text.Rich;

namespace PulseOffice.UI.Controls.Shapes;

public sealed record ShapeTextPlacement(Rect Bounds, double PixelsPerPoint, double RotationDegrees = 0);

public sealed record ShapeTextEditStart(string Id, ShapeObject Shape, ShapeTextPlacement Placement, ShapeSurroundings Backdrop)
{
    public string? Typed { get; init; }

    public string? Placeholder { get; init; }

    public string? Name { get; init; }

    public bool StartsRightToLeft { get; init; }
}

public sealed record ShapeTextEdited(string Id, ShapeObject Original, ShapeObject Edited)
{
    public bool Changed => !Equals(Original, Edited);
}

public sealed record ShapeTextProbe(ShapeObject Shape, int Start, int End)
{
    public const string Character = "x";
}

public sealed record PendingShapeFormat(int Caret, string Before, Func<ShapeObject, int, int, ShapeObject> Format);

public sealed class ShapeTextEditor : Decorator
{
    private readonly IShapeTextEditing _editing;
    private readonly IShapeTextInk _ink;
    private readonly IShapeBrushes _brushes;
    private readonly TextBox _box;
    private ShapeObject? _original;
    private ShapeObject? _base;
    private bool _startsRightToLeft;
    private string? _id;
    private bool _committing;
    private PendingShapeFormat? _pending;
    private readonly ICaretWord _words;
    private readonly PulseOffice.UI.Controls.Text.Rich.TextFlowFrame _flow = new();
    private readonly ShapeListText _frames = new();
    private readonly IShapeListKeys _listKeys;
    private readonly IShapeTextArea _area;
    private readonly PulseOffice.UI.Controls.Text.Rich.TextFrameComposer _composer = new(new ListLabels());
    private readonly PulseOffice.UI.Controls.Text.Editing.InlineTextEditor _inline;
    private ShapeTextPlacement? _placement;
    private Color _inkColour;
    private string? _language;
    private TextFields? _fields;

    private readonly PulseOffice.UI.Controls.Text.ITextEditingFocus _focus;

    public ShapeTextEditor(IShapeTextEditing editing, IShapeTextInk ink, IShapeBrushes brushes, PulseOffice.UI.Controls.Text.ITextEditingFocus focus, ICaretWord words, IShapeListKeys? listKeys = null, IShapeTextArea? area = null)
    {
        _listKeys = listKeys ?? new ShapeListKeys();
        _area = area ?? new ShapeTextArea();
        _words = words;
        _focus = focus;
        _editing = editing;
        _ink = ink;
        _brushes = brushes;
        _box = new TextBox
        {
            AcceptsReturn = true,
            AcceptsTab = false,
            Background = Brushes.Transparent,
            Foreground = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            MinHeight = 0,
            MinWidth = 0,
            ContextFlyout = null,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        _box.Styles.Add(Transparent(":focus"));
        _box.Styles.Add(Transparent(":pointerover"));
        _box.Styles.Add(Transparent(string.Empty));
        _inline = new PulseOffice.UI.Controls.Text.Editing.InlineTextEditor(
            _box, new PulseOffice.UI.Controls.Text.Rich.TextCaretGeometry(), new PlainTextPositions(), new CaretRowNavigation(), new PulseOffice.Text.Input.PreeditComposer(), words);
        Child = _inline;
        Overlay();
        IsVisible = false;
        Cursor = new Cursor(StandardCursorType.Ibeam);
        RenderTransformOrigin = RelativePoint.Center;

        _box.TextChanged += (_, _) =>
        {
            if (!IsEditing) return;
            Recompose();
            LiveChanged?.Invoke(this, EventArgs.Empty);
        };
        _box.AddHandler(KeyDownEvent, OnKey, RoutingStrategies.Tunnel);
        _box.PropertyChanged += (_, change) =>
        {
            if (IsEditing && change.Property == TextBox.TextProperty)
            {
                ApplyPending();
                Follow();
            }
            if (!IsEditing || (change.Property != TextBox.SelectionStartProperty && change.Property != TextBox.SelectionEndProperty)) return;
            if (_pending is { } pending && _box.Text == pending.Before
                && Selection != (pending.Caret, pending.Caret)) Drop();
            SelectionMoved?.Invoke(this, EventArgs.Empty);
        };
        _box.LostFocus += (_, _) => Dispatcher.UIThread.Post(() =>
        {
            if (IsEditing && !_box.IsFocused && !_focus.KeepsEditing(this)) Commit();
        }, DispatcherPriority.Input);
    }

    public void Attach(PulseOffice.UI.Controls.Text.ITextBoxPrimarySelection primary)
    {
        ArgumentNullException.ThrowIfNull(primary);
        primary.Attach(_box);
        _inline.PrimarySelection = primary;
    }

    public ShapeTextEditor() : this(new ShapeTextEditing(), new ShapeTextInk(), new ShapeBrushes(), new PulseOffice.UI.Controls.Text.TextEditingFocus(), new CaretWord()) { }

    public event EventHandler? LiveChanged;

    public event EventHandler<ShapeTextEdited>? Committed;

    public event EventHandler? Exited;

    public event EventHandler? SelectionMoved;

    public IBrush SelectionBrush
    {
        get => _box.SelectionBrush ?? Brushes.Transparent;
        set
        {
            _box.SelectionBrush = value;
            _inline.SelectionBrush = value;
        }
    }

    public bool IsEditing => _id is not null;

    public string? EditingId => _id;

    public TextBox Box => _box;

    public bool InPlace => _base is { } shape && InPlaceFor(shape.Style.Text.Layout);

    public PulseOffice.UI.Controls.Text.Rich.ComposedTextFrame? Frame => _inline.Frame;

    public bool InPlaceFor(TextLayout layout)
    {
        ArgumentNullException.ThrowIfNull(layout);
        return _flow.Composes(layout);
    }

    public ShapeObject? Live => _base is { } shape ? _editing.WithText(shape, _box.Text ?? string.Empty) : null;

    private void Follow()
    {
        if (_base is { } shape) _base = Started(_editing.WithText(shape, _box.Text ?? string.Empty));
    }

    private ShapeObject Started(ShapeObject shape) =>
        _startsRightToLeft && _editing.PlainText(shape).Length == 0 ? shape with { Directions = [PulseOffice.Text.Rich.Bidi.TextDirection.RightToLeft] } : shape;

    private ShapeObject Settled(ShapeObject edited, ShapeObject original) =>
        _startsRightToLeft && _editing.PlainText(edited).Length == 0 ? edited with { Directions = original.Directions } : edited;

    public (int Start, int End) Selection =>
        (Math.Min(_box.SelectionStart, _box.SelectionEnd), Math.Max(_box.SelectionStart, _box.SelectionEnd));

    public bool HasPendingFormat => _pending is not null;

    public event EventHandler? PendingChanged;

    public ShapeTextProbe? PendingProbe()
    {
        if (!IsEditing || _pending is not { } pending || _base is not { } shape) return null;
        if ((_box.Text ?? string.Empty) != pending.Before) return null;
        var text = _editing.Normalized(pending.Before);
        if (pending.Caret > text.Length) return null;
        var probed = _editing.WithText(shape, text.Insert(pending.Caret, ShapeTextProbe.Character));
        return new ShapeTextProbe(pending.Format(probed, pending.Caret, pending.Caret + 1), pending.Caret, pending.Caret + 1);
    }

    public (int Start, int End)? FormatRange()
    {
        var (start, end) = Selection;
        if (end > start) return (start, end);
        var word = _words.Around(_box.Text ?? string.Empty, start);
        return word.End > word.Start ? word : null;
    }

    public void Pend(Func<ShapeObject, int, int, ShapeObject> format)
    {
        ArgumentNullException.ThrowIfNull(format);
        if (!IsEditing) return;
        var caret = Selection.Start;
        var before = _box.Text ?? string.Empty;
        _pending = _pending is { } previous && previous.Caret == caret && previous.Before == before
            ? previous with { Format = (shape, from, to) => format(previous.Format(shape, from, to), from, to) }
            : new PendingShapeFormat(caret, before, format);
        PendingChanged?.Invoke(this, EventArgs.Empty);
        _box.Focus();
    }

    private void ApplyPending()
    {
        if (_pending is not { } pending || _base is not { } shape) return;
        var before = _editing.Normalized(pending.Before);
        var after = _editing.Normalized(_box.Text ?? string.Empty);
        if (after == before) return;
        Drop();
        var grown = after.Length - before.Length;
        if (grown <= 0 || pending.Caret > before.Length
            || !after.StartsWith(before[..pending.Caret], StringComparison.Ordinal)
            || !after.EndsWith(before[pending.Caret..], StringComparison.Ordinal)) return;
        _base = pending.Format(_editing.WithText(shape, after), pending.Caret, pending.Caret + grown);
    }

    private void Drop()
    {
        if (_pending is null) return;
        _pending = null;
        PendingChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Begin(ShapeTextEditStart start)
    {
        ArgumentNullException.ThrowIfNull(start);
        Commit();
        _pending = null;
        _id = start.Id;
        _original = start.Shape;
        _startsRightToLeft = start.StartsRightToLeft;
        _base = Started(start.Shape);
        var text = _editing.PlainText(start.Shape);
        Restyle(start.Shape, start.Backdrop);
        Place(start.Placement);
        IsVisible = true;
        _box.PlaceholderText = start.Placeholder;
        Avalonia.Automation.AutomationProperties.SetName(_box, start.Name);
        _box.Text = start.Typed is { } typed ? text + typed : text;
        _box.Focus();
        _box.SelectionStart = _box.SelectionEnd = _box.CaretIndex = _box.Text?.Length ?? 0;
        LiveChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Place(ShapeTextPlacement placement)
    {
        ArgumentNullException.ThrowIfNull(placement);
        _placement = placement;
        var text = _base?.Style.Text ?? ShapeTextStyle.Default;
        if (InPlaceFor(text.Layout))
        {
            Canvas.SetLeft(this, placement.Bounds.X);
            Canvas.SetTop(this, placement.Bounds.Y);
            Width = Math.Max(placement.Bounds.Width, 1);
            Height = Math.Max(placement.Bounds.Height, 1);
            RenderTransform = null;
            _scale = placement.PixelsPerPoint;
            Recompose();
            return;
        }
        Overlay();
        var bounds = _flow.Box(Inner(placement.Bounds), text.Layout);
        var degrees = _flow.Degrees(text.Layout, text.RotationDegrees, placement.RotationDegrees);
        Canvas.SetLeft(this, bounds.X);
        Canvas.SetTop(this, bounds.Y);
        Width = Math.Max(bounds.Width, 1);
        Height = Math.Max(bounds.Height, 1);
        RenderTransformOrigin = new RelativePoint(placement.Bounds.Center.X - bounds.X, placement.Bounds.Center.Y - bounds.Y, RelativeUnit.Absolute);
        RenderTransform = Math.Abs(degrees % 360) < 0.001 ? null : new RotateTransform(degrees);
        if (_base is { } shape) Typeset(shape, placement.PixelsPerPoint);
        _scale = placement.PixelsPerPoint;
    }

    public Rect Inner(Rect whole)
    {
        if (_base is not { } shape) return whole;
        var margins = _area.Margins(shape, whole.Width, whole.Height);
        return new Rect(whole.X + margins.Left, whole.Y + margins.Top, margins.Width(whole.Width), margins.Height(whole.Height));
    }

    private void Recompose()
    {
        if (_placement is not { } placement || Live is not { } shape || !InPlaceFor(shape.Style.Text.Layout)) return;
        _box.Opacity = 0;
        _box.IsHitTestVisible = false;
        var whole = placement.Bounds;
        var margins = _area.Margins(shape, whole.Width, whole.Height);
        var bounds = new Rect(whole.X + margins.Left, whole.Y + margins.Top, margins.Width(whole.Width), margins.Height(whole.Height));
        var frame = _composer.Compose(
            _frames.Framed(shape, placement.RotationDegrees), bounds, _frames.Theme(shape, _inkColour),
            _fields ?? new TextFields(0, DateTime.Now, Language: _language), placement.PixelsPerPoint / PulseOffice.UI.Controls.Text.Rich.ParagraphTypesetter.PointToTwip);
        _inline.Update(frame, whole);
    }

    private void Overlay()
    {
        _box.Opacity = 1;
        _box.IsHitTestVisible = true;
        _inline.Release();
    }

    public void Reformat(ShapeObject formatted, ShapeSurroundings backdrop)
    {
        ArgumentNullException.ThrowIfNull(formatted);
        if (!IsEditing) return;
        var (start, end) = Selection;
        _base = formatted;
        Restyle(formatted, backdrop);
        if (_placement is { } placement) Place(placement);
        _box.Text = _editing.PlainText(formatted);
        _box.SelectionStart = start;
        _box.SelectionEnd = end;
        _box.Focus();
        Recompose();
        LiveChanged?.Invoke(this, EventArgs.Empty);
    }

    public ShapeTextEdited? Commit()
    {
        if (_committing || _id is not { } id || _original is not { } original || Live is not { } edited) return null;
        _committing = true;
        try
        {
            _id = null;
            _pending = null;
            _original = null;
            _base = null;
            IsVisible = false;
            Overlay();
            var result = new ShapeTextEdited(id, original, Settled(edited, original));
            Committed?.Invoke(this, result);
            return result;
        }
        finally
        {
            _committing = false;
        }
    }

    private double _scale = 1;

    private void Restyle(ShapeObject shape, ShapeSurroundings backdrop)
    {
        var ink = _brushes.Colour(_ink.Resolve(shape.Style, Behind(shape.Style.Fill, backdrop).Hex), Colors.Black);
        _inkColour = ink;
        _language = backdrop.Language;
        _fields = backdrop.Fields;
        var caret = new SolidColorBrush(ink);
        _box.CaretBrush = caret;
        _inline.CaretBrush = caret;
        Typeset(shape, _scale);
    }

    private ShapeSurroundings Behind(ShapeFill fill, ShapeSurroundings backdrop) => _brushes.Behind(fill, backdrop);

    private void Typeset(ShapeObject shape, double pixelsPerPoint)
    {
        var style = shape.Style.Text;
        var run = _editing.RunAt(shape, 0, 0);
        var inset = style.Inset.ToPoints() * pixelsPerPoint;
        _box.FontFamily = new FontFamily(run.Family is { Length: > 0 } family ? family : style.Family);
        _box.FontSize = Math.Max(1, (run.Size is { } size && size > 0 ? size : style.Size) * pixelsPerPoint);
        _box.FontWeight = run.Bold || style.Bold ? FontWeight.Bold : FontWeight.Normal;
        _box.FontStyle = run.Italic || style.Italic ? FontStyle.Italic : FontStyle.Normal;
        _box.Padding = new Thickness(inset);
        _box.TextWrapping = style.Wrap ? TextWrapping.Wrap : TextWrapping.NoWrap;
        _box.TextAlignment = style.Horizontal switch
        {
            TextHorizontalPlacement.Left => TextAlignment.Left,
            TextHorizontalPlacement.Right => TextAlignment.Right,
            TextHorizontalPlacement.Justify => TextAlignment.Justify,
            _ => TextAlignment.Center,
        };
        _box.VerticalContentAlignment = style.Vertical switch
        {
            TextVerticalPlacement.Top => VerticalAlignment.Top,
            TextVerticalPlacement.Bottom => VerticalAlignment.Bottom,
            _ => VerticalAlignment.Center,
        };
    }

    private void OnKey(object? sender, KeyEventArgs e)
    {
        if (ListKey(e) is { } listKey && Live is { } live && _listKeys.Press(live, Selection.Start, Selection.End, listKey) is { } listed)
        {
            _base = listed;
            Recompose();
            LiveChanged?.Invoke(this, EventArgs.Empty);
            e.Handled = true;
            return;
        }
        if (e.Key == Key.Tab && e.KeyModifiers == KeyModifiers.None && Live is not null)
        {
            InsertTab();
            e.Handled = true;
            return;
        }
        if (e.Key == Key.Tab && e.KeyModifiers == KeyModifiers.Shift && Live is not null)
        {
            RemoveTabBeforeCaret();
            e.Handled = true;
            return;
        }
        var commit = e.Key == Key.Escape
            || e.Key == Key.Enter && (e.KeyModifiers.HasFlag(KeyModifiers.Control) || e.KeyModifiers.HasFlag(KeyModifiers.Meta));
        if (!commit) return;
        Commit();
        Exited?.Invoke(this, EventArgs.Empty);
        e.Handled = true;
    }

    private void InsertTab()
    {
        var text = _box.Text ?? string.Empty;
        var (start, end) = (Math.Clamp(Math.Min(_box.SelectionStart, _box.SelectionEnd), 0, text.Length), Math.Clamp(Math.Max(_box.SelectionStart, _box.SelectionEnd), 0, text.Length));
        _box.Text = string.Concat(text.AsSpan(0, start), "\t", text.AsSpan(end));
        _box.SelectionStart = start + 1;
        _box.SelectionEnd = start + 1;
        _box.CaretIndex = start + 1;
    }

    private void RemoveTabBeforeCaret()
    {
        var text = _box.Text ?? string.Empty;
        if (_box.SelectionStart != _box.SelectionEnd) return;
        var caret = Math.Clamp(_box.CaretIndex, 0, text.Length);
        if (caret == 0 || text[caret - 1] != '\t') return;
        _box.Text = text.Remove(caret - 1, 1);
        _box.SelectionStart = caret - 1;
        _box.SelectionEnd = caret - 1;
        _box.CaretIndex = caret - 1;
    }

    private ShapeListKey? ListKey(KeyEventArgs e) => (e.Key, e.KeyModifiers) switch
    {
        (Key.Tab, KeyModifiers.None) => ShapeListKey.Indent,
        (Key.Tab, KeyModifiers.Shift) => ShapeListKey.Outdent,
        (Key.Enter, KeyModifiers.None) => ShapeListKey.Return,
        (Key.Back, KeyModifiers.None) => ShapeListKey.Backspace,
        _ => null,
    };

    private Style Transparent(string state)
    {
        var style = new Style(selector => (state.Length == 0 ? selector.OfType<TextBox>() : selector.OfType<TextBox>().Class(state))
            .Template().OfType<Border>().Name("PART_BorderElement"));
        style.Setters.Add(new Setter(Border.BackgroundProperty, Brushes.Transparent));
        style.Setters.Add(new Setter(Border.BorderBrushProperty, Brushes.Transparent));
        style.Setters.Add(new Setter(Border.BorderThicknessProperty, new Thickness(0)));
        return style;
    }
}
