using System.Globalization;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using PulseOffice.Localization;
using PulseOffice.UI.Theming;

namespace PulseOffice.Sheets.UI.CellFormat;

public sealed class SparklineBoundField : UserControl
{
    private readonly ComboBox _mode;
    private readonly TextBox _value;

    public SparklineBoundField(string accessibleName, SparklineAxisBound bound, double? manual, ITextCatalog texts)
    {
        ArgumentNullException.ThrowIfNull(texts);

        _mode = new ComboBox
        {
            ItemsSource = new[] { texts["sparkline.bound.individual"], texts["sparkline.bound.group"], texts["sparkline.bound.custom"] },
            SelectedIndex = (int)bound,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        AutomationProperties.SetName(_mode, accessibleName);
        _value = new TextBox
        {
            Text = manual?.ToString(CultureInfo.CurrentCulture) ?? string.Empty,
            IsVisible = bound == SparklineAxisBound.Custom,
        }.Sized(TextBox.WidthProperty, m => m.Scaled(90)).HoldsCode();
        AutomationProperties.SetName(_value, texts["sparkline.bound.value"]);
        _mode.SelectionChanged += (_, _) =>
        {
            _value.IsVisible = Bound == SparklineAxisBound.Custom;
            Changed?.Invoke(this, EventArgs.Empty);
        };
        _value.LostFocus += (_, _) => Changed?.Invoke(this, EventArgs.Empty);

        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 6 };
        Grid.SetColumn(_value, 1);
        row.Children.Add(_mode);
        row.Children.Add(_value);
        Content = row;
    }

    public event EventHandler? Changed;

    public ComboBox Mode => _mode;

    public TextBox ValueBox => _value;

    public SparklineAxisBound Bound => _mode.SelectedIndex switch
    {
        1 => SparklineAxisBound.Group,
        2 => SparklineAxisBound.Custom,
        _ => SparklineAxisBound.Individual,
    };

    public double? Manual =>
        Bound == SparklineAxisBound.Custom
        && double.TryParse(_value.Text, NumberStyles.Float, CultureInfo.CurrentCulture, out var value)
        && double.IsFinite(value)
            ? value
            : null;
}
