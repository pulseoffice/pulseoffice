using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Tables;

public sealed record TableEdgeActions(Action AddRow, Action AddColumn);

public interface ITableEdgeChrome
{
    bool IsShown { get; }

    Rect? Table { get; }

    void Show(Control host, Rect table, TableEdgeActions actions);

    void Hide();

    void AddRow();

    void AddColumn();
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
    private TableEdgeActions? _actions;

    public TableEdgeChrome(ITextCatalog texts)
    {
        _texts = texts ?? throw new ArgumentNullException(nameof(texts));
        _row = Edge("table.edge.addRow", () => AddRow());
        _column = Edge("table.edge.addColumn", () => AddColumn());
        _layer.Children.Add(_row);
        _layer.Children.Add(_column);
        _texts.LanguageChanged += (_, _) => Name();
    }

    public bool IsShown => _host is not null;

    public Rect? Table { get; private set; }

    public Point RowButton => new(Canvas.GetLeft(_row), Canvas.GetTop(_row));

    public Point ColumnButton => new(Canvas.GetLeft(_column), Canvas.GetTop(_column));

    public void Show(Control host, Rect table, TableEdgeActions actions)
    {
        ArgumentNullException.ThrowIfNull(host);
        _actions = actions;
        Table = table;
        Canvas.SetLeft(_row, table.X + table.Width / 2 - ButtonSize / 2);
        Canvas.SetTop(_row, table.Bottom + Gap);
        Canvas.SetLeft(_column, table.Right + Gap);
        Canvas.SetTop(_column, table.Y + table.Height / 2 - ButtonSize / 2);
        if (ReferenceEquals(_host, host)) return;
        Hide();
        if (AdornerLayer.GetAdornerLayer(host) is not { } layer) return;
        AdornerLayer.SetAdornedElement(_layer, host);
        AdornerLayer.SetIsClipEnabled(_layer, false);
        layer.Children.Add(_layer);
        _host = host;
        _actions = actions;
        Table = table;
    }

    public void Hide()
    {
        if (_host is not null && _layer.Parent is AdornerLayer layer) layer.Children.Remove(_layer);
        _host = null;
        Table = null;
    }

    public void AddRow() => _actions?.AddRow();

    public void AddColumn() => _actions?.AddColumn();

    private Button Edge(string key, Action run)
    {
        var button = new Button
        {
            Content = "+",
            Width = ButtonSize,
            Height = ButtonSize,
            Padding = default,
            FontSize = 13,
            FontWeight = FontWeight.Bold,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            CornerRadius = new CornerRadius(ButtonSize / 2),
            BorderThickness = new Thickness(1),
            Focusable = true,
            IsTabStop = true,
            Tag = key,
        }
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
