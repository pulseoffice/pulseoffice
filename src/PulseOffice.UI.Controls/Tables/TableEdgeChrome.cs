using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Tables;

public readonly record struct TableEdgeSegment(double Start, double End);

public sealed record TableEdgeLine(int Index, double Position, double Size)
{
    public IReadOnlyList<TableEdgeSegment> Segments { get; init; } = [];

    public bool Same(TableEdgeLine other) =>
        other is not null && Index == other.Index && Position.Equals(other.Position) && Size.Equals(other.Size) && Segments.SequenceEqual(other.Segments);
}

public sealed record TableEdgeGrid(IReadOnlyList<TableEdgeLine> Columns, IReadOnlyList<TableEdgeLine> Rows)
{
    public static TableEdgeGrid None { get; } = new([], []);

    public bool Same(TableEdgeGrid other) =>
        other is not null && Columns.Count == other.Columns.Count && Rows.Count == other.Rows.Count
        && Columns.Zip(other.Columns).All(pair => pair.First.Same(pair.Second)) && Rows.Zip(other.Rows).All(pair => pair.First.Same(pair.Second));
}

public sealed record TableEdgeActions(Action AddRow, Action AddColumn)
{
    public TableEdgeGrid Grid { get; init; } = TableEdgeGrid.None;

    public Action<int, double>? ResizeColumn { get; init; }

    public Action<int, double>? ResizeRow { get; init; }
}

public interface ITableEdgeChrome
{
    bool IsShown { get; }

    Rect? Table { get; }

    TableEdgeGrid Grid { get; }

    void Show(Control host, Rect table, TableEdgeActions actions);

    void Hide();

    void AddRow();

    void AddColumn();

    void ResizeColumn(int index, double size);

    void ResizeRow(int index, double size);
}

public sealed class TableEdgeChrome : ITableEdgeChrome
{
    public const double ButtonSize = 18;
    public const double Gap = 4;

    private readonly ITextCatalog _texts;
    private readonly Canvas _layer = new() { ClipToBounds = false };
    private readonly Button _row;
    private readonly Button _column;
    private Control? _host;
    private ScrollViewer? _scroller;
    private TableEdgeActions? _actions;
    private readonly TableSizeHandles _handles;

    public TableEdgeChrome(ITextCatalog texts)
    {
        _texts = texts ?? throw new ArgumentNullException(nameof(texts));
        _row = Edge("table.edge.addRow", () => AddRow());
        _column = Edge("table.edge.addColumn", () => AddColumn());
        _layer.Children.Add(_row);
        _layer.Children.Add(_column);
        _handles = new TableSizeHandles(_layer, texts, (column, index, size) =>
        {
            if (column) ResizeColumn(index, size);
            else ResizeRow(index, size);
        });
        _texts.LanguageChanged += (_, _) => Name();
    }

    public bool IsShown => _host is not null;

    public Rect? Table { get; private set; }

    public TableEdgeGrid Grid => _actions?.Grid ?? TableEdgeGrid.None;

    public Point RowButton => new(Canvas.GetLeft(_row), Canvas.GetTop(_row));

    public Point ColumnButton => new(Canvas.GetLeft(_column), Canvas.GetTop(_column));

    public void Show(Control host, Rect table, TableEdgeActions actions)
    {
        ArgumentNullException.ThrowIfNull(host);
        _actions = actions;
        Table = table;
        var size = Extent(InterfaceMetrics.GetCurrent(host));
        Canvas.SetLeft(_row, table.X + table.Width / 2 - size / 2);
        Canvas.SetTop(_row, table.Bottom + Gap);
        Canvas.SetLeft(_column, table.Right + Gap);
        Canvas.SetTop(_column, table.Y + table.Height / 2 - size / 2);
        _handles.Place(table, actions);
        if (ReferenceEquals(_host, host))
        {
            ClipToViewport();
            return;
        }
        Hide();
        if (AdornerLayer.GetAdornerLayer(host) is not { } layer) return;
        AdornerLayer.SetAdornedElement(_layer, host);
        AdornerLayer.SetIsClipEnabled(_layer, false);
        layer.Children.Add(_layer);
        _host = host;
        _actions = actions;
        Table = table;
        _scroller = host.FindAncestorOfType<ScrollViewer>();
        if (_scroller is not null) _scroller.ScrollChanged += OnScrollChanged;
        ClipToViewport();
    }

    public void Hide()
    {
        if (_host is not null && _layer.Parent is AdornerLayer layer) layer.Children.Remove(_layer);
        if (_scroller is not null) _scroller.ScrollChanged -= OnScrollChanged;
        _scroller = null;
        _host = null;
        Table = null;
    }

    private void OnScrollChanged(object? sender, ScrollChangedEventArgs e) => ClipToViewport();

    private void ClipToViewport()
    {
        if (_host is null || _scroller is null || _scroller.TranslatePoint(default, _host) is not { } origin)
        {
            _layer.Clip = null;
            return;
        }
        _layer.Clip = new RectangleGeometry(new Rect(origin, _scroller.Bounds.Size));
    }

    public void AddRow() => _actions?.AddRow();

    public void AddColumn() => _actions?.AddColumn();

    public IReadOnlyList<Control> SizeHandles => _handles.Handles;

    public Rect? VisibleArea => (_layer.Clip as RectangleGeometry)?.Rect;

    public void ResizeColumn(int index, double size)
    {
        if (size > 0) _actions?.ResizeColumn?.Invoke(index, size);
    }

    public void ResizeRow(int index, double size)
    {
        if (size > 0) _actions?.ResizeRow?.Invoke(index, size);
    }

    public static double Extent(DesignTokens.Metrics metrics) =>
        Math.Max(metrics.Scaled(ButtonSize), Math.Round(metrics.TargetHeight * 0.8));

    private Button Edge(string key, Action run)
    {
        var button = new Button
        {
            Content = new IconView(PulseOffice.UI.Icons.InterfaceGlyphs.Plus, m => m.IconOf(12)),
            Padding = default,
            MinHeight = 0,
            MinWidth = 0,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            BorderThickness = new Thickness(1),
            Focusable = true,
            IsTabStop = true,
            Tag = key,
        }.Sized(Button.HeightProperty, Extent).Sized(Button.WidthProperty, Extent)
            .Sized(Button.CornerRadiusProperty, m => new CornerRadius(Extent(m) / 2))
            .Themed(Button.BackgroundProperty, Palette.Keys.SurfaceRaised)
            .Themed(Button.BorderBrushProperty, Palette.Keys.BorderStrong)
            .Themed(Button.ForegroundProperty, Palette.Keys.TextPrimary);
        ToolTip.SetTip(button, _texts[key]);
        Avalonia.Automation.AutomationProperties.SetName(button, _texts[key]);
        button.Click += (_, e) =>
        {
            run();
            e.Handled = true;
        };
        return button;
    }

    private void Name()
    {
        foreach (var button in new[] { _row, _column })
            if (button.Tag is string key)
            {
                ToolTip.SetTip(button, _texts[key]);
                Avalonia.Automation.AutomationProperties.SetName(button, _texts[key]);
            }
    }
}
