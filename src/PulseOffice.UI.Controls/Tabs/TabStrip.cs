using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Tabs;

public readonly record struct TabGeometry(double Start, double Padding, double Gap, double FontSize);

public abstract class TabStrip<TItem> : ThemedSurface
{
    private readonly List<(int Index, Rect Bounds, FormattedText Text)> _tabs = [];

    private IReadOnlyList<TItem> _items = [];
    private int _selected;
    private int _hovered = -1;
    private bool _keyboardFocus;
    private int _first;
    private double _arranged = double.NaN;
    private int _dragFrom = -1;
    private Point _dragOrigin;
    private int _dropAt = -1;

    protected TabStrip(DesignTokens.Metrics metrics)
    {
        Metrics = metrics;
        FocusAdorner = null;
    }

    protected DesignTokens.Metrics Metrics { get; }

    protected bool Reachable
    {
        get;
        init
        {
            field = value;
            Focusable = value;
        }
    }

    protected IReadOnlyList<TItem> Items => _items;

    protected int SelectedIndex => _selected;

    public Rect? BoundsOf(int index)
    {
        if (_tabs.Count == 0) Layout();
        foreach (var tab in _tabs)
            if (tab.Index == index) return tab.Bounds;
        return null;
    }

    protected int HoveredIndex => _hovered;

    protected abstract TabGeometry Geometry { get; }

    protected abstract string Title(TItem item);

    protected virtual bool Visible(TItem item) => true;

    protected abstract void DrawTab(DrawingContext context, TItem item, Rect bounds, FormattedText text, bool selected, bool hovered);

    protected virtual void DrawBackground(DrawingContext context)
    {
    }

    protected abstract void Chosen(int index, TItem item);

    protected virtual void SecondaryPressed(int index, TItem item)
    {
    }

    protected virtual void DoubleTappedOn(int index, TItem item)
    {
    }

    protected virtual void Pressed(int index, TItem item)
    {
    }

    protected virtual bool Mirrored => false;

    protected virtual bool CanReorder => false;

    protected virtual void Reordered(int from, int to)
    {
    }

    public bool CanScrollBack => _first > 0;

    public bool CanScrollForward
    {
        get
        {
            if (_tabs.Count == 0) return false;
            var width = double.IsNaN(_arranged) ? Bounds.Width : _arranged;
            return Mirrored ? _tabs[^1].Bounds.X < 0 : _tabs[^1].Bounds.Right > width;
        }
    }

    public void ScrollTabs(int delta)
    {
        var count = _items.Count(Visible);
        var first = Math.Clamp(_first + delta, 0, Math.Max(count - 1, 0));
        if (delta > 0 && !CanScrollForward) return;
        if (first == _first) return;
        _first = first;
        Layout();
        InvalidateVisual();
    }

    public int DropPosition => _dropAt;

    protected void Present(IReadOnlyList<TItem> items, int selected)
    {
        ArgumentNullException.ThrowIfNull(items);
        _items = items;
        _selected = selected;
        Announce();
        _hovered = -1;
        InvalidateMeasure();
        InvalidateVisual();
    }

    protected void Swap(IReadOnlyList<TItem> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        _items = items;
        Announce();
    }

    private void Announce()
    {
        if (_selected >= 0 && _selected < _items.Count) Avalonia.Automation.AutomationProperties.SetName(this, Title(_items[_selected]));
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var placed = Place(availableSize.Width);
        var width = placed.Count == 0 ? 0 : placed[^1].Bounds.Right;
        return new Size(Math.Min(width, availableSize.Width), Height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        _arranged = finalSize.Width;
        Layout();
        return base.ArrangeOverride(finalSize);
    }

    private void Layout()
    {
        var width = double.IsNaN(_arranged) ? Bounds.Width : _arranged;
        var placed = Place(width);
        _first = Math.Clamp(_first, 0, Math.Max(placed.Count - 1, 0));
        var selected = placed.FindIndex(tab => tab.Index == _selected);
        if (selected >= 0 && selected < _first) _first = selected;
        while (selected > _first && width > 0 && placed[selected].Bounds.Right - Skipped(placed) > width) _first++;

        var skipped = Skipped(placed);
        _tabs.Clear();
        foreach (var (index, bounds, text) in placed)
        {
            var shifted = bounds.WithX(bounds.X - skipped);
            if (Mirrored) shifted = shifted.WithX(width - shifted.Right);
            _tabs.Add((index, shifted, text));
        }
    }

    private double Skipped(List<(int Index, Rect Bounds, FormattedText Text)> placed) =>
        _first == 0 || placed.Count == 0 ? 0 : placed[_first].Bounds.X - placed[0].Bounds.X;

    protected virtual bool FitsAvailableWidth => false;

    private const double FittedPadding = 4;

    private List<(int Index, Rect Bounds, FormattedText Text)> Place(double available)
    {
        var geometry = Geometry;
        var texts = new List<(int Index, FormattedText Text)>();
        for (var index = 0; index < _items.Count; index++)
        {
            if (!Visible(_items[index])) continue;
            texts.Add((index, new FormattedText(
                Title(_items[index]),
                System.Globalization.CultureInfo.CurrentUICulture,
                FlowDirection.LeftToRight,
                new Typeface(FontFamily.Default, FontStyle.Normal, index == _selected ? FontWeight.SemiBold : FontWeight.Normal),
                geometry.FontSize,
                Brushes.Black)));
        }

        var padding = geometry.Padding;
        var gaps = geometry.Start + geometry.Gap * Math.Max(0, texts.Count - 1);
        double Total(double pad) => gaps + texts.Sum(entry => entry.Text.Width + pad * 2);
        var fitting = FitsAvailableWidth && texts.Count > 1 && double.IsFinite(available) && available > 0 && Total(padding) > available;
        if (fitting)
        {
            padding = Math.Min(padding, FittedPadding);
            if (Total(padding) > available) Elide(texts, available - gaps, padding);
        }

        var placed = new List<(int Index, Rect Bounds, FormattedText Text)>();
        var x = geometry.Start;
        foreach (var (index, text) in texts)
        {
            var width = text.Width + padding * 2;
            placed.Add((index, new Rect(x, 0, width, Height), text));
            x += width + geometry.Gap;
        }
        return placed;
    }

    private void Elide(List<(int Index, FormattedText Text)> texts, double room, double padding)
    {
        var chosen = texts.FindIndex(entry => entry.Index == _selected);
        var others = texts.Count - (chosen >= 0 ? 1 : 0);
        var kept = chosen >= 0 ? Math.Min(texts[chosen].Text.Width + padding * 2, room / 2) : 0;
        var share = others > 0 ? Math.Max(padding * 2 + 8, (room - kept) / others) : room;
        for (var i = 0; i < texts.Count; i++)
        {
            var limit = (i == chosen ? kept : share) - padding * 2;
            if (texts[i].Text.Width <= limit) continue;
            texts[i].Text.Trimming = TextTrimming.CharacterEllipsis;
            texts[i].Text.MaxTextWidth = Math.Max(8, limit);
            texts[i].Text.MaxLineCount = 1;
        }
    }

    public sealed override void Render(DrawingContext context)
    {
        DrawBackground(context);
        foreach (var (index, bounds, text) in _tabs)
            if (index < _items.Count)
            {
                context.FillRectangle(Brushes.Transparent, bounds);
                DrawTab(context, _items[index], bounds, text, index == _selected, index == _hovered);
                if (index == _selected && IsFocused && _keyboardFocus) DrawFocus(context, bounds);
            }
        DrawDropMarker(context);
    }

    private void DrawDropMarker(DrawingContext context)
    {
        if (_dropAt < 0 || _tabs.Count == 0) return;
        var accent = Accent();
        var before = _tabs.FirstOrDefault(tab => tab.Index >= _dropAt);
        var x = before.Text is not null
            ? (Mirrored ? before.Bounds.Right : before.Bounds.X)
            : (Mirrored ? _tabs[^1].Bounds.X : _tabs[^1].Bounds.Right);
        context.FillRectangle(accent, new Rect(x - 1, 2, 2, Bounds.Height - 2));
    }

    private IBrush Accent() => this.FindResource("PulseAccent") as IBrush ?? Brushes.SteelBlue;

    private int InsertionAt(Point point)
    {
        foreach (var (index, bounds, _) in _tabs)
        {
            var centre = bounds.X + bounds.Width / 2;
            if (Mirrored ? point.X > centre : point.X < centre) return index;
        }
        return _items.Count;
    }

    private void DrawFocus(DrawingContext context, Rect bounds)
    {
        var accent = Accent();
        context.DrawRectangle(null, new Pen(accent, 2), new RoundedRect(bounds.Deflate(new Thickness(1, 3, 1, 1)), Metrics.RadiusTight));
    }

    public bool FocusFromKeyboard()
    {
        if (_tabs.Count == 0) return false;
        Focusable = true;
        return Focus(NavigationMethod.Directional);
    }

    protected override void OnGotFocus(FocusChangedEventArgs e)
    {
        base.OnGotFocus(e);
        _keyboardFocus = e.NavigationMethod is NavigationMethod.Tab or NavigationMethod.Directional;
        InvalidateVisual();
    }

    protected override void OnLostFocus(FocusChangedEventArgs e)
    {
        base.OnLostFocus(e);
        Focusable = Reachable;
        InvalidateVisual();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || _tabs.Count == 0) return;
        var position = _tabs.FindIndex(tab => tab.Index == _selected);
        var target = e.Key switch
        {
            Key.Right => Mirrored ? (position - 1 + _tabs.Count) % _tabs.Count : (position + 1) % _tabs.Count,
            Key.Left => Mirrored ? (position + 1) % _tabs.Count : (position - 1 + _tabs.Count) % _tabs.Count,
            Key.Home => 0,
            Key.End => _tabs.Count - 1,
            _ => -1,
        };
        if (target < 0) return;
        e.Handled = true;
        _keyboardFocus = true;
        var index = _tabs[target].Index;
        if (index == _selected) return;
        _selected = index;
        Announce();
        InvalidateMeasure();
        InvalidateVisual();
        Chosen(index, _items[index]);
    }

    protected void SelectAt(int index)
    {
        if (index < 0 || index >= _items.Count) return;
        if (index != _selected)
        {
            _selected = index;
            Announce();
            InvalidateMeasure();
            InvalidateVisual();
        }
        Chosen(index, _items[index]);
    }

    private int At(Point point)
    {
        foreach (var (index, bounds, _) in _tabs)
            if (bounds.Contains(point)) return index;
        return -1;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var point = e.GetPosition(this);
        if (_dragFrom >= 0 && e.GetCurrentPoint(this).Properties.IsLeftButtonPressed
            && (_dropAt >= 0 || Math.Abs(point.X - _dragOrigin.X) > Metrics.SpacingSmall))
        {
            _dropAt = InsertionAt(point);
            InvalidateVisual();
        }
        var hovered = At(point);
        if (hovered == _hovered) return;
        _hovered = hovered;
        InvalidateVisual();
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        _hovered = -1;
        InvalidateVisual();
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        var index = At(e.GetPosition(this));
        if (index < 0 || index >= _items.Count) return;

        if (index != _selected)
        {
            _selected = index;
            Announce();
            InvalidateMeasure();
            InvalidateVisual();
            Chosen(index, _items[index]);
        }

        if (e.GetCurrentPoint(this).Properties.IsRightButtonPressed) SecondaryPressed(index, _items[index]);
        else
        {
            Pressed(index, _items[index]);
            if (CanReorder)
            {
                _dragFrom = index;
                _dragOrigin = e.GetPosition(this);
                _dropAt = -1;
                e.Pointer.Capture(this);
            }
        }
        e.Handled = true;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        var from = _dragFrom;
        var drop = _dropAt;
        _dragFrom = -1;
        _dropAt = -1;
        if (from < 0) return;
        e.Pointer.Capture(null);
        InvalidateVisual();
        if (drop < 0) return;
        var to = drop > from ? drop - 1 : drop;
        if (to != from) Reordered(from, Math.Clamp(to, 0, _items.Count - 1));
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        _dragFrom = -1;
        if (_dropAt < 0) return;
        _dropAt = -1;
        InvalidateVisual();
    }

    protected override void OnDoubleTapped(TappedEventArgs e)
    {
        base.OnDoubleTapped(e);
        var index = At(e.GetPosition(this));
        if (index < 0 || index >= _items.Count) return;
        DoubleTappedOn(index, _items[index]);
        e.Handled = true;
    }
}
