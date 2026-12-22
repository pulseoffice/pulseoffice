using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using PulseOffice.UI.Icons;

namespace PulseOffice.UI.Controls;

public sealed class OverflowStrip : Grid
{
    private const double Step = 120;
    private readonly ScrollViewer _scroller;
    private readonly GlyphButton _back;
    private readonly GlyphButton _forward;

    public OverflowStrip(Control content, string backName, string forwardName)
    {
        ArgumentNullException.ThrowIfNull(content);
        ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto");
        _scroller = new ScrollViewer
        {
            Content = content,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
        };
        _back = new GlyphButton(InterfaceGlyphs.ChevronLeft, backName, () => ScrollBy(-Step)) { IsVisible = false };
        _forward = new GlyphButton(InterfaceGlyphs.ChevronRight, forwardName, () => ScrollBy(Step)) { IsVisible = false };
        SetColumn(_back, 1);
        SetColumn(_forward, 2);
        Children.Add(_scroller);
        Children.Add(_back);
        Children.Add(_forward);
        _scroller.ScrollChanged += (_, _) => Follow();
        _scroller.AddHandler(PointerWheelChangedEvent, OnWheel, RoutingStrategies.Tunnel);
    }

    public ScrollViewer Scroller => _scroller;

    public bool Overflows => _scroller.Extent.Width > _scroller.Viewport.Width + 0.5;

    public void ScrollBy(double delta)
    {
        var limit = Math.Max(0, _scroller.Extent.Width - _scroller.Viewport.Width);
        _scroller.Offset = new Vector(Math.Clamp(_scroller.Offset.X + delta, 0, limit), _scroller.Offset.Y);
    }

    public void Reveal(Control item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (item.TranslatePoint(default, _scroller.Content as Visual ?? _scroller) is not { } at) return;
        var left = at.X;
        var right = left + item.Bounds.Width;
        var offset = _scroller.Offset.X;
        var width = _scroller.Viewport.Width;
        if (width <= 0) return;
        if (left < offset) ScrollBy(left - offset);
        else if (right > offset + width) ScrollBy(right - offset - width);
    }

    private void OnWheel(object? sender, PointerWheelEventArgs e)
    {
        if (!Overflows) return;
        var delta = Math.Abs(e.Delta.X) > Math.Abs(e.Delta.Y) ? e.Delta.X : e.Delta.Y;
        if (delta == 0) return;
        ScrollBy(-delta * Step / 2);
        e.Handled = true;
    }

    private void Follow()
    {
        var overflows = Overflows;
        _back.IsVisible = overflows;
        _forward.IsVisible = overflows;
        _back.IsEnabled = _scroller.Offset.X > 0.5;
        _forward.IsEnabled = _scroller.Offset.X < _scroller.Extent.Width - _scroller.Viewport.Width - 0.5;
    }
}
