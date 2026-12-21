using Avalonia;
using Avalonia.Controls;
using PulseOffice.UI.Controls.Text;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Choices;

public sealed class FittingGridPanel : Panel, INaturalWidth
{
    private const double CheckGlyph = 32;

    private readonly ILabelWidth _widths;

    public FittingGridPanel() : this(null)
    {
    }

    public FittingGridPanel(ILabelWidth? widths) => _widths = widths ?? new LabelWidth(new ThemeInterfaceFont());
    private int _columns = 1;
    private double[] _heights = [];

    public int MaximumColumns { get; init; } = 2;

    public static readonly StyledProperty<double> ColumnGapProperty = AvaloniaProperty.Register<FittingGridPanel, double>(nameof(ColumnGap), 2);

    static FittingGridPanel() => AffectsMeasure<FittingGridPanel>(ColumnGapProperty);

    public double ColumnGap
    {
        get => GetValue(ColumnGapProperty);
        set => SetValue(ColumnGapProperty, value);
    }

    public double RowGap { get; init; } = 2;

    public int Columns => _columns;

    public double NaturalWidth
    {
        get
        {
            if (Children.Count == 0) return 0;
            var widest = Children.Max(child => child is CheckBox { Content: string label } box
                ? Math.Ceiling(_widths.Of(label, box.FontSize)) + CheckGlyph
                : child.MinWidth);
            return Math.Min(MaximumColumns, Children.Count) * (widest + ColumnGap) - ColumnGap;
        }
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        if (Children.Count == 0) return default;
        foreach (var child in Children) child.Measure(Size.Infinity);

        var natural = Children.Max(child => child.DesiredSize.Width);
        var least = Children.Max(child => child.MinWidth > 0 ? Math.Min(child.MinWidth, child.DesiredSize.Width) : child.DesiredSize.Width);
        var fitting = double.IsInfinity(availableSize.Width) ? MaximumColumns : (int)((availableSize.Width + ColumnGap) / (least + ColumnGap));
        _columns = Math.Clamp(fitting, 1, Math.Max(1, MaximumColumns));

        var room = (availableSize.Width + ColumnGap) / _columns - ColumnGap;
        var width = Math.Max(0, Math.Min(natural, room));
        _heights = new double[(Children.Count + _columns - 1) / _columns];
        for (var index = 0; index < Children.Count; index++)
        {
            Children[index].Measure(new Size(width, double.PositiveInfinity));
            _heights[index / _columns] = Math.Max(_heights[index / _columns], Children[index].DesiredSize.Height);
        }

        return new Size(_columns * (width + ColumnGap) - ColumnGap, _heights.Sum() + RowGap * (_heights.Length - 1));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var width = Math.Max(0, (finalSize.Width + ColumnGap) / _columns - ColumnGap);
        var top = 0.0;
        for (var index = 0; index < Children.Count; index++)
        {
            var row = index / _columns;
            if (index > 0 && index % _columns == 0) top += _heights[row - 1] + RowGap;
            Children[index].Arrange(new Rect(index % _columns * (width + ColumnGap), top, width, _heights[row]));
        }

        return finalSize;
    }
}
