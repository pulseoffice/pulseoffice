using Avalonia;
using Avalonia.Controls;

namespace PulseOffice.UI.Controls.Panels;

public sealed class FillingWrapPanel : Panel
{
    public static readonly StyledProperty<double> SpacingProperty = AvaloniaProperty.Register<FillingWrapPanel, double>(nameof(Spacing));

    public static readonly StyledProperty<double> LineSpacingProperty = AvaloniaProperty.Register<FillingWrapPanel, double>(nameof(LineSpacing));

    private const double Rounding = 0.01;

    static FillingWrapPanel() => AffectsMeasure<FillingWrapPanel>(SpacingProperty, LineSpacingProperty);

    public double Spacing
    {
        get => GetValue(SpacingProperty);
        set => SetValue(SpacingProperty, value);
    }

    public double LineSpacing
    {
        get => GetValue(LineSpacingProperty);
        set => SetValue(LineSpacingProperty, value);
    }

    public required Control Filling { get; init; }

    public bool KeepsFillingWhole { get; init; }

    protected override Size MeasureOverride(Size availableSize)
    {
        foreach (var child in Children) child.Measure(new Size(availableSize.Width, double.PositiveInfinity));
        var lines = Lines(availableSize.Width);
        foreach (var line in lines.Where(line => line.Contains(Filling)))
            Filling.Measure(new Size(FillingWidth(line, availableSize.Width), double.PositiveInfinity));
        return new Size(lines.Select(WidthOf).DefaultIfEmpty().Max(), lines.Sum(HeightOf) + LineSpacing * Math.Max(0, lines.Count - 1));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var top = 0.0;
        foreach (var line in Lines(finalSize.Width))
        {
            var left = 0.0;
            var height = HeightOf(line);
            foreach (var child in line)
            {
                var width = child == Filling ? FillingWidth(line, finalSize.Width) : child.DesiredSize.Width;
                child.Arrange(new Rect(left, top, width, height));
                left += width + Spacing;
            }

            top += height + LineSpacing;
        }

        return finalSize;
    }

    private List<List<Control>> Lines(double available)
    {
        var lines = new List<List<Control>>();
        var used = 0.0;
        foreach (var child in Children.Where(child => child.IsVisible))
        {
            var width = Least(child);
            if (lines.Count == 0 || used + Spacing + width > available + Rounding)
            {
                lines.Add([child]);
                used = width;
                continue;
            }

            lines[^1].Add(child);
            used += Spacing + width;
        }

        return lines;
    }

    private double Least(Control child) => child == Filling && !KeepsFillingWhole ? Math.Min(child.MinWidth, child.DesiredSize.Width) : child.DesiredSize.Width;

    private double FillingWidth(List<Control> line, double available) =>
        double.IsInfinity(available)
            ? Filling.DesiredSize.Width
            : Math.Max(0, available - line.Where(child => child != Filling).Sum(child => child.DesiredSize.Width + Spacing));

    private double WidthOf(List<Control> line) => line.Sum(child => child.DesiredSize.Width) + Spacing * (line.Count - 1);

    private static double HeightOf(List<Control> line) => line.Max(child => child.DesiredSize.Height);
}
