using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.UI.Controls.Text;
using PulseOffice.UI.Theming;

namespace PulseOffice.Sheets.UI.DataDialogs;

public sealed record SketchCell(string Text, bool Header = false, bool Marked = false, bool Number = false);

public sealed class CellGridSketch : UserControl
{
    private readonly IBrush _line = new SolidColorBrush(Color.FromRgb(0xD1, 0xD5, 0xDB));
    private readonly IBrush _headerFill = new SolidColorBrush(Color.FromRgb(0xF3, 0xF4, 0xF6));
    private readonly IBrush _markFill = new SolidColorBrush(Color.FromRgb(0xDC, 0xFC, 0xE7));

    private const double CellPadding = 10;
    private const double WidestCell = 132;

    private readonly ILabelWidth _widths;
    private readonly LedgerDialogKit _kit;
    private readonly Grid _grid = new();
    private readonly double _cellWidth;

    public CellGridSketch(LedgerDialogKit kit, double cellWidth = 58, ILabelWidth? widths = null)
    {
        _widths = widths ?? new LabelWidth(new ThemeInterfaceFont());
        _kit = kit ?? throw new ArgumentNullException(nameof(kit));
        _cellWidth = cellWidth;
        Content = new Border
        {
            Background = Brushes.White,
            BorderBrush = _line,
            BorderThickness = new Thickness(1, 1, 0, 0),
            HorizontalAlignment = HorizontalAlignment.Left,
            Child = _grid,
        };
    }

    public IReadOnlyList<IReadOnlyList<SketchCell>> Shown { get; private set; } = [];

    public double Room { get; set; } = double.PositiveInfinity;

    private double[] Widths(IReadOnlyList<IReadOnlyList<SketchCell>> rows, int columns)
    {
        double[] widths = [.. Enumerable.Range(0, columns).Select(column => WidthOf(rows, column))];
        var spare = widths.Sum(width => width - _cellWidth);
        var excess = widths.Sum() + 1 - Room;
        if (excess <= 0 || spare <= 0) return widths;
        var kept = Math.Max(0, 1 - excess / spare);
        return [.. widths.Select(width => Math.Floor(_cellWidth + (width - _cellWidth) * kept))];
    }

    private double WidthOf(IReadOnlyList<IReadOnlyList<SketchCell>> rows, int column)
    {
        var widest = rows.Where(row => column < row.Count).Max(row => _widths.Of(
            row[column].Text, InterfaceMetrics.GetCurrent(this).FontSizeSmall, row[column].Header ? FontWeight.SemiBold : FontWeight.Normal));
        return Math.Clamp(Math.Ceiling(widest) + CellPadding, _cellWidth, Math.Max(_cellWidth, WidestCell));
    }

    public void Show(IReadOnlyList<IReadOnlyList<SketchCell>> rows)
    {
        Shown = rows ?? throw new ArgumentNullException(nameof(rows));
        _grid.Children.Clear();
        _grid.RowDefinitions.Clear();
        _grid.ColumnDefinitions.Clear();
        IsVisible = rows.Count > 0;
        if (rows.Count == 0) return;

        var columns = rows.Max(row => row.Count);
        foreach (var width in Widths(rows, columns)) _grid.ColumnDefinitions.Add(new ColumnDefinition(width, GridUnitType.Pixel));
        for (var row = 0; row < rows.Count; row++)
        {
            _grid.RowDefinitions.Add(new RowDefinition(20, GridUnitType.Pixel));
            for (var column = 0; column < rows[row].Count; column++)
            {
                var cell = rows[row][column];
                var border = new Border
                {
                    Background = cell.Marked ? _markFill : cell.Header ? _headerFill : Brushes.White,
                    BorderBrush = _line,
                    BorderThickness = new Thickness(0, 0, 1, 1),
                    Child = new TextBlock
                    {
                        Text = cell.Text,
                        FontWeight = cell.Header ? FontWeight.SemiBold : FontWeight.Normal,
                        Foreground = Brushes.Black,
                        HorizontalAlignment = cell.Number ? HorizontalAlignment.Right : HorizontalAlignment.Left,
                        VerticalAlignment = VerticalAlignment.Center,
                        Margin = new Thickness(4, 0),
                        TextTrimming = TextTrimming.CharacterEllipsis,
                    }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall),
                };
                ToolTip.SetTip(border, cell.Text.Length > 8 ? cell.Text : null);
                Grid.SetRow(border, row);
                Grid.SetColumn(border, column);
                _grid.Children.Add(border);
            }
        }
    }
}
