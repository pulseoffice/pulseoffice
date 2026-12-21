using PulseOffice.UI.Theming;
using System.Globalization;
using Avalonia.Controls;
using PulseOffice.Charts;

namespace PulseOffice.UI.Controls.Charts;

public sealed class ChartStatisticalEditor : UserControl
{
    private readonly ChartQuartileMethod[] _methods = [ChartQuartileMethod.Exclusive, ChartQuartileMethod.Inclusive];
    private readonly ChartParentLabels[] _parents = [ChartParentLabels.Overlapping, ChartParentLabels.Banner, ChartParentLabels.None];

    private readonly ChartEditorFields _fields;
    private readonly ChartStatisticalLayout _original;
    private readonly TextBox _binCount;
    private readonly TextBox _binWidth;
    private readonly TextBox _underflow;
    private readonly TextBox _overflow;
    private readonly CheckBox _closedRight;
    private readonly ComboBox _quartiles;
    private readonly CheckBox _meanMarker;
    private readonly CheckBox _meanLine;
    private readonly CheckBox _innerPoints;
    private readonly CheckBox _outliers;
    private readonly TextBox _subtotals;
    private readonly ComboBox _parentLabels;
    private readonly bool _loading;

    public ChartStatisticalEditor(ChartEditorFields fields, ChartType type, ChartStatisticalLayout layout)
    {
        _fields = fields ?? throw new ArgumentNullException(nameof(fields));
        _original = layout ?? ChartStatisticalLayout.Automatic;
        _loading = true;
        _binCount = fields.Number("chart.statistics.binCount", Edited);
        _binWidth = fields.Number("chart.statistics.binWidth", Edited);
        _underflow = fields.Number("chart.statistics.underflow", Edited);
        _overflow = fields.Number("chart.statistics.overflow", Edited);
        _closedRight = fields.Check("chart.statistics.closedRight", Edited);
        _quartiles = fields.Choice("chart.statistics.quartiles", _methods.Select(method => $"chart.statistics.quartiles.{fields.Lower(method.ToString())}"), Edited);
        _meanMarker = fields.Check("chart.statistics.meanMarker", Edited);
        _meanLine = fields.Check("chart.statistics.meanLine", Edited);
        _innerPoints = fields.Check("chart.statistics.innerPoints", Edited);
        _outliers = fields.Check("chart.statistics.outliers", Edited);
        _subtotals = fields.Text("chart.statistics.subtotals", "chart.statistics.subtotals.hint", Edited);
        _parentLabels = fields.Choice("chart.statistics.parentLabels", _parents.Select(labels => $"chart.statistics.parentLabels.{fields.Lower(labels.ToString())}"), Edited);

        var stack = new StackPanel().Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);
        if (type is ChartType.Histogram or ChartType.Pareto)
        {
            stack.Children.Add(fields.Pair(fields.Field("chart.statistics.binCount", _binCount), fields.Field("chart.statistics.binWidth", _binWidth)));
            stack.Children.Add(fields.Pair(fields.Field("chart.statistics.underflow", _underflow), fields.Field("chart.statistics.overflow", _overflow)));
            stack.Children.Add(_closedRight);
        }
        else if (type is ChartType.BoxPlot)
        {
            stack.Children.Add(fields.Field("chart.statistics.quartiles", _quartiles));
            stack.Children.Add(_meanMarker);
            stack.Children.Add(_meanLine);
            stack.Children.Add(_innerPoints);
            stack.Children.Add(_outliers);
        }
        else if (type is ChartType.Waterfall)
            stack.Children.Add(fields.Field("chart.statistics.subtotals", _subtotals));
        else if (type is ChartType.Treemap)
            stack.Children.Add(fields.Field("chart.statistics.parentLabels", _parentLabels));
        Content = stack;

        _binCount.Text = _original.BinCount?.ToString(fields.Culture) ?? string.Empty;
        _binWidth.Text = fields.Shown(_original.BinWidth);
        _underflow.Text = fields.Shown(_original.Underflow);
        _overflow.Text = fields.Shown(_original.Overflow);
        _closedRight.IsChecked = _original.IntervalClosedRight;
        _quartiles.SelectedIndex = Math.Max(0, Array.IndexOf(_methods, _original.QuartileMethod));
        _meanMarker.IsChecked = _original.MeanMarker;
        _meanLine.IsChecked = _original.MeanLine;
        _innerPoints.IsChecked = _original.InnerPoints;
        _outliers.IsChecked = _original.Outliers;
        _subtotals.Text = string.Join(' ', _original.Subtotals.Select(point => (point + 1).ToString(fields.Culture)));
        _parentLabels.SelectedIndex = Math.Max(0, Array.IndexOf(_parents, _original.ParentLabels));
        _loading = false;
    }

    public static bool Applies(ChartType type) => type is ChartType.Histogram or ChartType.Pareto or ChartType.BoxPlot or ChartType.Waterfall or ChartType.Treemap;

    public event EventHandler? Changed;

    public ChartStatisticalLayout Layout
    {
        get
        {
            var layout = _original with
            {
                BinCount = _fields.Parsed(_binCount) is { } count && count >= 1 ? (int)Math.Min(Math.Round(count), 1000) : null,
                BinWidth = _fields.Parsed(_binWidth) is { } width && width > 0 && double.IsFinite(width) ? width : null,
                Underflow = Finite(_fields.Parsed(_underflow)),
                Overflow = Finite(_fields.Parsed(_overflow)),
                IntervalClosedRight = _closedRight.IsChecked == true,
                QuartileMethod = _methods[Math.Clamp(_quartiles.SelectedIndex, 0, _methods.Length - 1)],
                MeanMarker = _meanMarker.IsChecked == true,
                MeanLine = _meanLine.IsChecked == true,
                InnerPoints = _innerPoints.IsChecked == true,
                Outliers = _outliers.IsChecked == true,
                Subtotals = Points(_subtotals.Text),
                ParentLabels = _parents[Math.Clamp(_parentLabels.SelectedIndex, 0, _parents.Length - 1)],
            };
            return layout.IsAutomatic ? ChartStatisticalLayout.Automatic : layout;
        }
    }

    private double? Finite(double? value) => value is { } number && double.IsFinite(number) ? number : null;

    private int[] Points(string? text) =>
        [.. (text ?? string.Empty)
            .Split([' ', ',', ';'], StringSplitOptions.RemoveEmptyEntries)
            .Select(item => int.TryParse(item, NumberStyles.Integer, _fields.Culture, out var point) ? point - 1 : -1)
            .Where(point => point >= 0)
            .Distinct()
            .Order()];

    private void Edited()
    {
        if (_loading) return;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
