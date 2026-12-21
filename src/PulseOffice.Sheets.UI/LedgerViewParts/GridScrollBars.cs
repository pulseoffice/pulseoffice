using Avalonia;
using Avalonia.Automation;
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

    public GridScrollBars(SheetGridView grid, Control surface, PulseOffice.Localization.ITextCatalog texts)
    {
        _grid = grid;
        Vertical = Bar(Orientation.Vertical, texts["ledger.scroll.vertical"]);
        Horizontal = Bar(Orientation.Horizontal, texts["ledger.scroll.horizontal"]);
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

        Vertical.ValueChanged += (_, e) => Move(new Vector(_grid.ScrollPosition.X, e.NewValue));
        Horizontal.ValueChanged += (_, e) => Move(new Vector(e.NewValue, _grid.ScrollPosition.Y));
        _grid.ViewportMoved += (_, _) => Follow();
        _grid.Painted += (_, _) => QueueFollow();
        _grid.SizeChanged += (_, _) => Follow();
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

    private void Move(Vector position)
    {
        if (_following) return;
        _grid.ScrollPosition = position;
    }

    private static void Show(ScrollBar bar, double value, double maximum, double page, double step)
    {
        bar.Maximum = Math.Max(maximum, value);
        bar.ViewportSize = page;
        bar.LargeChange = Math.Max(page - step, step);
        bar.SmallChange = step;
        bar.Value = value;
    }

    private void PlaceVertical(bool mirrored)
    {
        var column = mirrored ? 0 : 2;
        Grid.SetColumn(Vertical, column);
        Grid.SetColumn(_corner, column);
        Horizontal.FlowDirection = mirrored ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
    }

    private static ScrollBar Bar(Orientation orientation, string name)
    {
        var bar = new ScrollBar
        {
            Orientation = orientation,
            Visibility = ScrollBarVisibility.Visible,
            AllowAutoHide = false,
            Focusable = false,
        }.Themed(ScrollBar.BackgroundProperty, Palette.Keys.SurfaceRaised);
        AutomationProperties.SetName(bar, name);
        return bar;
    }
}
