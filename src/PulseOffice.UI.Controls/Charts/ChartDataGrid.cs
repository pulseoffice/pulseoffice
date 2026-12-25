using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using PulseOffice.Charts;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Charts;

public sealed record ChartDataGridServices(ITextCatalog Texts, IChartDataText Text, ISystemClipboardText? Clipboard);

public sealed class ChartDataGrid : UserControl
{
    private const double CategoryWidth = 120;
    private const double ValueWidth = 90;

    private readonly ChartDataGridServices _services;
    private readonly CultureInfo _culture;
    private readonly List<string> _categories = [];
    private readonly List<string> _names = [];
    private readonly List<List<string>> _values = [];
    private readonly Grid _cells = new();
    private readonly TextBlock _notice = new() { IsVisible = false, TextWrapping = Avalonia.Media.TextWrapping.Wrap };
    private ChartData _source;
    private (int Row, int Series) _focus = (-1, -1);

    public ChartDataGrid(ChartData data, CultureInfo culture, ChartDataGridServices services)
    {
        _services = services ?? throw new ArgumentNullException(nameof(services));
        _culture = culture ?? throw new ArgumentNullException(nameof(culture));
        _source = data ?? throw new ArgumentNullException(nameof(data));
        Load(data);

        var tools = new WrapPanel().Sized(WrapPanel.ItemSpacingProperty, m => m.SpacingSmall).Sized(WrapPanel.LineSpacingProperty, m => m.SpacingSmall);
        tools.Children.Add(Tool("chart.data.addRow", AddRow));
        tools.Children.Add(Tool("chart.data.removeRow", RemoveRow));
        tools.Children.Add(Tool("chart.data.addSeries", AddSeries));
        tools.Children.Add(Tool("chart.data.removeSeries", RemoveSeries));
        if (services.Clipboard is not null) tools.Children.Add(Tool("chart.data.paste", () => _ = PasteAsync()));

        var scroller = new ScrollViewer
        {
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            Content = _cells,
        };
        var panel = new DockPanel();
        DockPanel.SetDock(tools, Dock.Top);
        tools.Sized(WrapPanel.MarginProperty, m => new Thickness(0, 0, 0, m.SpacingSmall));
        panel.Children.Add(tools);
        DockPanel.SetDock(_notice, Dock.Top);
        _notice.Sized(TextBlock.MarginProperty, m => new Thickness(0, 0, 0, m.SpacingSmall)).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);
        panel.Children.Add(_notice);
        panel.Children.Add(scroller);
        Content = panel;
        AutomationProperties.SetName(this, Texts["chart.data.grid"]);
        Rebuild();
    }

    public event EventHandler? Changed;

    public ChartData Data => new(
        [.. _categories],
        [.. _names.Select((name, series) => new ChartSeries(name, [.. _values[series].Select(Value)]) { ColorHex = series < _source.Series.Count ? _source.Series[series].ColorHex : null })])
    {
        Palette = _source.Palette,
        OrdinalCategories = _source.OrdinalCategories,
    };

    public IReadOnlyList<TextBox> Boxes => [.. _cells.Children.OfType<TextBox>()];

    public void AddRow()
    {
        var at = _focus.Row >= 0 ? _focus.Row + 1 : _categories.Count;
        _categories.Insert(at, string.Empty);
        foreach (var values in _values) values.Insert(at, string.Empty);
        Structure();
    }

    public void RemoveRow()
    {
        if (_categories.Count <= 1) return;
        var at = _focus.Row >= 0 && _focus.Row < _categories.Count ? _focus.Row : _categories.Count - 1;
        _categories.RemoveAt(at);
        foreach (var values in _values) values.RemoveAt(at);
        _focus = (-1, -1);
        Structure();
    }

    public void AddSeries()
    {
        var at = _focus.Series >= 0 ? _focus.Series + 1 : _names.Count;
        _names.Insert(at, Texts.Format("chart.series.fallback", _names.Count + 1));
        _values.Insert(at, [.. _categories.Select(_ => string.Empty)]);
        Structure();
    }

    public void RemoveSeries()
    {
        if (_names.Count <= 1) return;
        var at = _focus.Series >= 0 && _focus.Series < _names.Count ? _focus.Series : _names.Count - 1;
        _names.RemoveAt(at);
        _values.RemoveAt(at);
        _focus = (-1, -1);
        Structure();
    }

    public string? Notice => _notice.IsVisible ? _notice.Text : null;

    public bool Paste(string text)
    {
        if (_services.Text.Parse(text ?? string.Empty, _culture) is not { } pasted)
        {
            Tell(Texts["chart.data.pasteNoTable"]);
            return false;
        }
        Tell(null);
        _source = pasted with { Palette = _source.Palette };
        Load(pasted);
        Structure();
        return true;
    }

    private async Task PasteAsync()
    {
        if (_services.Clipboard is not { } clipboard) return;
        Paste(await clipboard.GetTextAsync().ConfigureAwait(true) ?? string.Empty);
    }

    private void Tell(string? message)
    {
        _notice.Text = message;
        _notice.IsVisible = message is not null;
    }

    private ITextCatalog Texts => _services.Texts;

    private void Load(ChartData data)
    {
        _categories.Clear();
        _names.Clear();
        _values.Clear();
        var rows = Math.Max(data.Categories.Count, data.Series.Count == 0 ? 0 : data.Series.Max(series => series.Values.Count));
        for (var row = 0; row < Math.Max(1, rows); row++)
            _categories.Add(row < data.Categories.Count ? data.Categories[row] : string.Empty);
        foreach (var series in data.Series)
        {
            _names.Add(series.Name);
            _values.Add([.. _categories.Select((_, row) => row < series.Values.Count ? _services.Text.Shown(series.Values[row], _culture) : string.Empty)]);
        }
        if (_names.Count == 0)
        {
            _names.Add(Texts.Format("chart.series.fallback", 1));
            _values.Add([.. _categories.Select(_ => string.Empty)]);
        }
    }

    private double Value(string text) => _services.Text.Number(text, _culture) ?? double.NaN;

    private void Structure()
    {
        Rebuild();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void Rebuild()
    {
        _cells.Children.Clear();
        _cells.RowDefinitions.Clear();
        _cells.ColumnDefinitions.Clear();
        for (var column = 0; column <= _names.Count; column++) _cells.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
        for (var row = 0; row <= _categories.Count; row++) _cells.RowDefinitions.Add(new RowDefinition(GridLength.Auto));

        var corner = new TextBlock { Text = Texts["chart.data.category"], VerticalAlignment = VerticalAlignment.Center }
            .Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall).Sized(TextBlock.MarginProperty, CellMargin).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);
        _cells.Children.Add(corner);

        for (var series = 0; series < _names.Count; series++)
        {
            var index = series;
            Place(Box(_names[series], text => _names[index] = text, (-1, index), Texts["chart.data.seriesName"]), 0, series + 1);
        }

        for (var row = 0; row < _categories.Count; row++)
        {
            var at = row;
            Place(Box(_categories[row], text => _categories[at] = text, (at, -1), Texts["chart.data.category"]), row + 1, 0);
            for (var series = 0; series < _names.Count; series++)
            {
                var index = series;
                var box = Box(_values[series][row], text => _values[index][at] = text, (at, index), $"{_names[index]} {_categories[at]}".Trim());
                box.TextAlignment = Avalonia.Media.TextAlignment.Right;
                Place(box, row + 1, series + 1);
            }
        }
    }

    private static Thickness CellMargin(DesignTokens.Metrics metrics) => new(0, 0, metrics.SpacingSmall / 2, metrics.SpacingSmall / 2);

    private TextBox Box(string text, Action<string> store, (int Row, int Series) cell, string name)
    {
        var width = cell.Series < 0 ? CategoryWidth : ValueWidth;
        var box = new TextBox { Text = text }.Sized(TextBox.WidthProperty, m => m.Scaled(width)).Sized(TextBox.MarginProperty, CellMargin);
        AutomationProperties.SetName(box, name);
        box.GotFocus += (_, _) => _focus = cell;
        box.PropertyChanged += (_, change) =>
        {
            if (change.Property != TextBox.TextProperty) return;
            store(box.Text ?? string.Empty);
            Changed?.Invoke(this, EventArgs.Empty);
        };
        return box;
    }

    private void Place(Control control, int row, int column)
    {
        Grid.SetRow(control, row);
        Grid.SetColumn(control, column);
        _cells.Children.Add(control);
    }

    private Button Tool(string key, Action action)
    {
        var button = new Button { Content = Texts[key] };
        button.Click += (_, _) => action();
        return button;
    }
}
