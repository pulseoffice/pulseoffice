using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Media;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Tabs;

public readonly record struct TabGeometry(double Start, double Padding, double Gap, double FontSize);

public readonly record struct PlacedTab(int Index, Rect Bounds, FormattedText Text, IconGeometry? Icon);

public abstract class TabStrip<TItem> : ThemedSurface, ITabStripAccess
{
    private TabStripAutomationPeer? _peer;

    private readonly List<PlacedTab> _tabs = [];

    private IReadOnlyList<TItem> _items = [];
    private int _selected;
    private int _hovered = -1;
    private bool _keyboardFocus;
    private int _first;
    private double _arranged = double.NaN;
    private int _dragFrom = -1;
    private Point _dragOrigin;
    private int _dropAt = -1;

    protected TabStrip()
    {
        FocusAdorner = null;
    }

    protected DesignTokens.Metrics Metrics => InterfaceMetrics.GetCurrent(this);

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

    public double NaturalWidth => Place(double.PositiveInfinity) is { Count: > 0 } placed ? placed[^1].Bounds.Right : 0;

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

    protected override Avalonia.Automation.Peers.AutomationPeer OnCreateAutomationPeer() => _peer = new TabStripAutomationPeer(this, this);

    int ITabStripAccess.TabCount => _items.Count;

    string ITabStripAccess.TabTitle(int index) => Title(_items[index]);

    bool ITabStripAccess.IsTabSelected(int index) => index == _selected;

    bool ITabStripAccess.IsTabShown(int index) => index < _items.Count && Visible(_items[index]);

    void ITabStripAccess.ChooseTab(int index)
    {
        if (index >= 0 && index < _items.Count) Chosen(index, _items[index]);
    }

    public string? ListName
    {
        get => _listName;
        set
        {
            _listName = value;
            Announce();
        }
    }

    private string? _listName;

    private void Announce()
    {
        _peer?.Refresh();
        if (ListName is { } name) Avalonia.Automation.AutomationProperties.SetName(this, name);
        else if (_selected >= 0 && _selected < _items.Count) Avalonia.Automation.AutomationProperties.SetName(this, Title(_items[_selected]));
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
        foreach (var tab in placed)
        {
            var shifted = tab.Bounds.WithX(tab.Bounds.X - skipped);
            if (Mirrored) shifted = shifted.WithX(width - shifted.Right);
            _tabs.Add(tab with { Bounds = shifted });
        }
    }

    private double Skipped(List<PlacedTab> placed) =>
        _first == 0 || placed.Count == 0 ? 0 : placed[_first].Bounds.X - placed[0].Bounds.X;

    protected virtual bool FitsAvailableWidth => false;

    private const double FittedPadding = 4;

    private List<PlacedTab> Place(double available)
    {
        var geometry = Geometry;
        var family = TextElement.GetFontFamily(this);
        var texts = new List<(int Index, FormattedText Text)>();
        for (var index = 0; index < _items.Count; index++)
        {
            if (!Visible(_items[index])) continue;
            texts.Add((index, new FormattedText(
                Title(_items[index]),
                System.Globalization.CultureInfo.CurrentUICulture,
                FlowDirection.LeftToRight,
                new Typeface(family, FontStyle.Normal, index == _selected ? FontWeight.SemiBold : FontWeight.Normal),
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
            if (Total(padding) > available)
            {
                if (IconTabs(texts, geometry, available) is { } compact) return compact;
                Elide(texts, available - gaps, padding);
            }
            else
            {
                padding = Math.Max(padding, (available - 0.5 - Total(0)) / (texts.Count * 2));
            }
        }

        var placed = new List<PlacedTab>();
        var x = geometry.Start;
        foreach (var (index, text) in texts)
        {
            var width = text.Width + padding * 2;
            placed.Add(new PlacedTab(index, new Rect(x, 0, width, Height), text, null));
            x += width + geometry.Gap;
        }
        return placed;
    }

    protected virtual IconGeometry? Icon(int index) => null;

    public bool ShowsIconOnly(int index) => _tabs.Any(tab => tab.Index == index && tab.Icon is not null);

    private const double WidestIconTab = 28;
    private const double NarrowestIconTab = 22;
    private const double TabIconSize = 16;

    private List<PlacedTab>? IconTabs(List<(int Index, FormattedText Text)> texts, TabGeometry geometry, double available)
    {
        if (texts.Any(entry => entry.Index != _selected && Icon(entry.Index) is null)) return null;
        var iconTabs = texts.Count(entry => entry.Index != _selected);
        var named = texts.Find(entry => entry.Index == _selected).Text;
        var room = available - geometry.Start - geometry.Gap * (texts.Count - 1);
        var wanted = named is null ? 0 : named.Width + FittedPadding * 2;
        var iconWidth = iconTabs == 0 ? 0 : Math.Clamp((room - wanted) / iconTabs, NarrowestIconTab, WidestIconTab);
        var free = room - iconTabs * iconWidth;
        if (named is not null && free < Math.Max(WidestIconTab, named.Width + FittedPadding * 2))
        {
            if (Icon(_selected) is null || room / texts.Count < NarrowestIconTab) return null;
            var even = Math.Min(WidestIconTab, room / texts.Count);
            var all = new List<PlacedTab>();
            var left = geometry.Start;
            foreach (var (index, _) in texts)
            {
                all.Add(new PlacedTab(index, new Rect(left, 0, even, Height), texts.Find(entry => entry.Index == index).Text, Icon(index)));
                left += even + geometry.Gap;
            }
            return all;
        }
        var nameWidth = named is null ? 0 : Math.Min(named.Width + geometry.Padding * 2, free);
        if (named is not null && named.Width > nameWidth - FittedPadding * 2) Trim(named, nameWidth - FittedPadding * 2);

        var placed = new List<PlacedTab>();
        var x = geometry.Start;
        foreach (var (index, text) in texts)
        {
            var chosen = index == _selected;
            var width = chosen ? nameWidth : iconWidth;
            placed.Add(new PlacedTab(index, new Rect(x, 0, width, Height), text, chosen ? null : Icon(index)));
            x += width + geometry.Gap;
        }
        return placed;
    }

    private void Trim(FormattedText text, double width)
    {
        text.Trimming = TextTrimming.CharacterEllipsis;
        text.MaxTextWidth = Math.Max(8, width);
        text.MaxLineCount = 1;
    }

    private const double IconIndicator = 2.5;

    private void DrawIconTab(DrawingContext context, Rect bounds, IconGeometry icon, bool selected, bool hovered)
    {
        if (hovered && !selected)
            context.DrawRectangle(Themed(Palette.Keys.Hover, Brushes.Transparent), null, new RoundedRect(bounds.Deflate(new Thickness(1, 3, 1, 5)), Metrics.RadiusTight));
        if (selected)
            context.DrawRectangle(Accent(), null, new RoundedRect(new Rect(bounds.X + 3, bounds.Bottom - IconIndicator, Math.Max(4, bounds.Width - 6), IconIndicator), IconIndicator / 2, IconIndicator / 2, 0, 0));
        var brush = selected ? this.FindResource("PulseAccentText") as IBrush ?? Accent()
            : Themed(hovered ? Palette.Keys.TextPrimary : Palette.Keys.TextSecondary, Accent());
        var scale = TabIconSize / IconGeometry.Grid;
        var origin = new Point(bounds.X + (bounds.Width - TabIconSize) / 2, bounds.Y + (bounds.Height - TabIconSize) / 2 - 1);
        using var _ = context.PushTransform(Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(origin.X, origin.Y));
        var pen = new Pen(brush, IconView.StrokeOnGrid) { LineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
        context.DrawGeometry(icon.Filled ? brush : null, icon.Filled ? null : pen, Avalonia.Media.Geometry.Parse(icon.Path));
    }

    private void Hover(int index)
    {
        _hovered = index;
        ToolTip.SetTip(this, index >= 0 && index < _items.Count && HoverTip(index) is { } tip ? tip : null);
        InvalidateVisual();
    }

    protected virtual string? HoverTip(int index) =>
        _tabs.Any(tab => tab.Index == index && (tab.Icon is not null || !double.IsPositiveInfinity(tab.Text.MaxTextWidth) && tab.Text.MaxTextWidth > 0))
            ? Title(_items[index])
            : null;

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != TextElement.FontFamilyProperty) return;
        InvalidateMeasure();
        InvalidateVisual();
    }

    private void Elide(List<(int Index, FormattedText Text)> texts, double room, double padding)
    {
        var chosen = texts.FindIndex(entry => entry.Index == _selected);
        var others = texts.Count - (chosen >= 0 ? 1 : 0);
        var kept = chosen >= 0 ? Math.Min(texts[chosen].Text.Width + padding * 2, Math.Max(room / 2, Math.Min(room * 0.7, room - others * (padding * 2 + 8)))) : 0;
        var share = others > 0 ? Math.Max(padding * 2 + 8, (room - kept) / others) : room;
        for (var i = 0; i < texts.Count; i++)
        {
            var limit = (i == chosen ? kept : share) - padding * 2;
            if (texts[i].Text.Width <= limit) continue;
            Trim(texts[i].Text, limit);
        }
    }

    public sealed override void Render(DrawingContext context)
    {
        DrawBackground(context);
        foreach (var (index, bounds, text, icon) in _tabs)
            if (index < _items.Count)
            {
                context.FillRectangle(Brushes.Transparent, bounds);
                if (icon is not null) DrawIconTab(context, bounds, icon, index == _selected, index == _hovered);
                else DrawTab(context, _items[index], bounds, text, index == _selected, index == _hovered);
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
        foreach (var (index, bounds, _, _) in _tabs)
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
        foreach (var (index, bounds, _, _) in _tabs)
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
        Hover(hovered);
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        Hover(-1);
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
