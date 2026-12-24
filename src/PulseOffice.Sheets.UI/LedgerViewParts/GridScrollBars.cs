using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.Sheets.UI.LedgerViewParts;

internal sealed class GridScrollBars
{
    private readonly SheetGridView _grid;
    private readonly ColumnDefinition _leading = new(GridLength.Auto);
    private readonly ColumnDefinition _middle = new(GridLength.Star);
    private readonly ColumnDefinition _trailing = new(GridLength.Auto);
    private readonly Border _corner;
    private bool _following;
    private bool _queued;
    private ScrollBar? _dragged;
    private Vector _pushAxis;
    private int _pushes;
    private bool _moved;
    private bool _clampedAtEnd;
    private Vector _before;
    private readonly DispatcherTimer _push = new() { Interval = TimeSpan.FromMilliseconds(40) };

    public GridScrollBars(SheetGridView grid, Control surface, PulseOffice.Localization.ITextCatalog texts)
    {
        _grid = grid;
        Vertical = Bar(Orientation.Vertical);
        Horizontal = Bar(Orientation.Horizontal);
        var live = new PulseOffice.UI.Controls.LiveLanguage.LiveTexts(texts);
        live.Name(Vertical, catalog => catalog["ledger.scroll.vertical"]);
        live.Name(Horizontal, catalog => catalog["ledger.scroll.horizontal"]);
        _corner = new Border().Themed(Border.BackgroundProperty, Palette.Keys.SurfaceRaised);

        Host = new Grid
        {
            ColumnDefinitions = { _leading, _middle, _trailing },
            RowDefinitions = new RowDefinitions("*,Auto"),
            Children = { surface, Vertical, Horizontal, _corner },
        };
        Grid.SetColumn(surface, 1);
        Grid.SetColumn(Horizontal, 1);
        Grid.SetRow(Horizontal, 1);
        Grid.SetRow(_corner, 1);
        PlaceVertical(false);

        Vertical.ValueChanged += (_, e) => Move(Vertical, new Vector(_grid.ScrollPosition.X, e.NewValue));
        Horizontal.ValueChanged += (_, e) => Move(Horizontal, new Vector(e.NewValue, _grid.ScrollPosition.Y));
        Vertical.Scroll += (_, e) => OnScroll(Vertical, e.ScrollEventType, new Vector(0, 1));
        Horizontal.Scroll += (_, e) => OnScroll(Horizontal, e.ScrollEventType, new Vector(1, 0));
        _grid.ViewportMoved += (_, _) => Follow();
        _grid.Painted += (_, _) => QueueFollow();
        _grid.SizeChanged += (_, _) => Follow();
        _push.Tick += (_, _) => PushAtEnd();
        Follow();
    }

    public Grid Host { get; }

    public ScrollBar Vertical { get; }

    public ScrollBar Horizontal { get; }

    public void Follow()
    {
        if (_following) return;
        _following = true;
        try
        {
            var limit = _grid.ScrollLimit;
            var page = _grid.ScrollPage;
            var step = _grid.ScrollStep;
            Show(Vertical, _grid.ScrollPosition.Y, limit.Y, page.Height, step.Y);
            Show(Horizontal, _grid.ScrollPosition.X, limit.X, page.Width, step.X);
            PlaceVertical(_grid.Mirrored);
        }
        finally
        {
            _following = false;
        }
    }

    private void QueueFollow()
    {
        if (_queued) return;
        _queued = true;
        Dispatcher.UIThread.Post(() =>
        {
            _queued = false;
            Follow();
        }, DispatcherPriority.Render);
    }

    public void Scrolled(ScrollBar bar, ScrollEventType kind) =>
        OnScroll(bar, kind, ReferenceEquals(bar, Vertical) ? new Vector(0, 1) : new Vector(1, 0));

    private void OnScroll(ScrollBar bar, ScrollEventType kind, Vector axis)
    {
        if (kind == ScrollEventType.ThumbTrack)
        {
            _dragged = bar;
            _pushAxis = axis;
            if (AtEnd(bar)) StartPushing();
            else _push.Stop();
        }
        else if (kind == ScrollEventType.EndScroll && ReferenceEquals(_dragged, bar))
        {
            _push.Stop();
            _dragged = null;
            Follow();
        }
        var clamped = _moved ? _clampedAtEnd : AtEnd(bar);
        var from = _moved ? _before : _grid.ScrollPosition;
        _moved = false;
        if (_following || !clamped) return;
        var step = kind switch
        {
            ScrollEventType.SmallIncrement => bar.SmallChange,
            ScrollEventType.LargeIncrement => bar.LargeChange,
            _ => 0,
        };
        if (step > 0) _grid.ScrollPosition = from + axis * step;
    }

    private static bool AtEnd(ScrollBar bar) => bar.Value >= bar.Maximum - 0.5;

    private void StartPushing()
    {
        if (_push.IsEnabled) return;
        _pushes = 0;
        _push.Start();
    }

    internal void PushAtEnd()
    {
        if (_dragged is not { } bar || !AtEnd(bar))
        {
            _push.Stop();
            return;
        }
        _pushes++;
        _grid.ScrollPosition += _pushAxis * bar.SmallChange * Math.Min(1 + _pushes / 5, 20);
        var reached = _pushAxis.Y > 0 ? _grid.ScrollPosition.Y : _grid.ScrollPosition.X;
        if (reached <= bar.Maximum + 0.5)
        {
            _push.Stop();
            return;
        }
        _following = true;
        try
        {
            bar.Maximum = reached;
            bar.Value = reached;
        }
        finally
        {
            _following = false;
        }
    }

    private void Move(ScrollBar bar, Vector position)
    {
        if (_following) return;
        _moved = true;
        _clampedAtEnd = AtEnd(bar);
        _before = _grid.ScrollPosition;
        _grid.ScrollPosition = _grid.SnappedToCells(position);
    }

    private void Show(ScrollBar bar, double value, double maximum, double page, double step)
    {
        var dragged = ReferenceEquals(bar, _dragged);
        if (!dragged) bar.Maximum = Math.Max(maximum, value);
        bar.ViewportSize = page;
        bar.LargeChange = Math.Max(page - step, step);
        bar.SmallChange = step;
        if (!dragged) bar.Value = value;
    }

    private void PlaceVertical(bool mirrored)
    {
        var column = mirrored ? 0 : 2;
        Grid.SetColumn(Vertical, column);
        Grid.SetColumn(_corner, column);
        Horizontal.FlowDirection = mirrored ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
    }

    private static ScrollBar Bar(Orientation orientation)
    {
        return new ScrollBar
        {
            Orientation = orientation,
            Visibility = ScrollBarVisibility.Visible,
            AllowAutoHide = false,
            Focusable = false,
        }.Themed(ScrollBar.BackgroundProperty, Palette.Keys.SurfaceRaised);
    }
}
