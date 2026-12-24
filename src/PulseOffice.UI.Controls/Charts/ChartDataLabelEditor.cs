using PulseOffice.UI.Theming;
using Avalonia.Controls;
using PulseOffice.Charts;

namespace PulseOffice.UI.Controls.Charts;

public sealed class ChartDataLabelEditor : UserControl
{
    private static readonly DataLabelPlacement[] Placements =
    [
        DataLabelPlacement.Automatic, DataLabelPlacement.Center, DataLabelPlacement.InsideEnd, DataLabelPlacement.InsideBase,
        DataLabelPlacement.OutsideEnd, DataLabelPlacement.Above, DataLabelPlacement.Below, DataLabelPlacement.Left, DataLabelPlacement.Right, DataLabelPlacement.BestFit,
    ];

    private readonly ChartEditorFields _fields;
    private readonly ChartDataLabelOptions _original;
    private readonly CheckBox _shown;
    private readonly CheckBox _value;
    private readonly CheckBox _percent;
    private readonly CheckBox _category;
    private readonly CheckBox _seriesName;
    private readonly CheckBox _cells;
    private readonly ComboBox _placement;
    private readonly TextBox _numberFormat;
    private readonly StackPanel _details;
    private bool _loading = true;

    public ChartDataLabelEditor(ChartEditorFields fields, bool shown, ChartDataLabelOptions options)
    {
        _fields = fields ?? throw new ArgumentNullException(nameof(fields));
        _original = options ?? ChartDataLabelOptions.ValuesOnly;
        _shown = fields.Check("chart.showDataLabels", Edited);
        _value = fields.Check("chart.labels.value", Edited);
        _percent = fields.Check("chart.labels.percent", Edited);
        _category = fields.Check("chart.labels.category", Edited);
        _seriesName = fields.Check("chart.labels.seriesName", Edited);
        _cells = fields.Check("chart.labels.cells", Edited);
        _placement = fields.Choice("chart.labels.placement", Placements.Select(placement => $"chart.labels.placement.{fields.Lower(placement.ToString())}"), Edited);
        _numberFormat = fields.Text("chart.numberFormat", "chart.numberFormat.source", Edited);

        Parts = new WrapPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Children = { _value, _percent, _category, _seriesName, _cells } }
            .Sized(WrapPanel.ItemSpacingProperty, m => m.SpacingMedium)
            .Sized(WrapPanel.LineSpacingProperty, m => m.SpacingSmall);
        _details = new StackPanel
        {
            Children =
            {
                Parts,
                fields.Field("chart.labels.placement", _placement),
                fields.Field("chart.numberFormat", _numberFormat),
            },
        }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);
        Content = new StackPanel { Children = { _shown, _details } }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);

        _shown.IsChecked = shown;
        _value.IsChecked = _original.ShowValue;
        _percent.IsChecked = _original.ShowPercent;
        _category.IsChecked = _original.ShowCategory;
        _seriesName.IsChecked = _original.ShowSeriesName;
        _cells.IsChecked = _original.ShowCellRange;
        _placement.SelectedIndex = Math.Max(0, Array.IndexOf(Placements, _original.Placement));
        _numberFormat.Text = _fields.ShownCode(_original.NumberFormat);
        _details.IsEnabled = shown;
        _loading = false;
    }

    public WrapPanel Parts { get; }

    public event EventHandler? Changed;

    public bool ShowsLabels => _shown.IsChecked == true;

    public ChartDataLabelOptions Options
    {
        get
        {
            var options = _original with
            {
                ShowValue = _value.IsChecked == true,
                ShowPercent = _percent.IsChecked == true,
                ShowCategory = _category.IsChecked == true,
                ShowSeriesName = _seriesName.IsChecked == true,
                ShowCellRange = _cells.IsChecked == true,
                Placement = _placement.SelectedIndex >= 0 && _placement.SelectedIndex < Placements.Length ? Placements[_placement.SelectedIndex] : DataLabelPlacement.Automatic,
                NumberFormat = _fields.CanonicalCode(_numberFormat),
            };
            return options.IsValuesOnly ? ChartDataLabelOptions.ValuesOnly : options;
        }
    }

    public CheckBox ShowToggle => _shown;

    private void Edited()
    {
        if (_loading) return;
        _details.IsEnabled = ShowsLabels;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
