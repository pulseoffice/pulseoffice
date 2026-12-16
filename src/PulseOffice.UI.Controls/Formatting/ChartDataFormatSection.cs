using Avalonia.Controls;
using Avalonia.Media;
using PulseOffice.Charts;
using PulseOffice.UI.Controls.Charts;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Formatting;

public sealed class ChartDataFormatSection : StackPanel
{
    private readonly ChartBinding _binding;
    private readonly ChartEditorFields _fields;
    private readonly TextBox _range = new();
    private readonly TextBlock _rangeError = new() { TextWrapping = TextWrapping.Wrap, IsVisible = false };
    private readonly ComboBox _layout;
    private readonly CheckBox _header;
    private readonly ChartSeriesRanges? _seriesRanges;
    private readonly bool _ready;
    private string _shownRange;

    public ChartDataFormatSection(ChartBinding binding, ChartEditorFields fields, DesignTokens.Metrics metrics)
    {
        _binding = binding;
        _fields = fields;
        Spacing = metrics.SpacingSmall;
        var settings = binding.Settings;
        var source = binding.Source;
        var hasRange = settings.SourceRange is not null && source.RangeValidator is not null;

        if (hasRange)
        {
            _range.Text = settings.SourceRange;
            _range.PlaceholderText = fields.Texts["chart.range"];
            Avalonia.Automation.AutomationProperties.SetName(_range, fields.Texts["chart.range"]);
            _range.TextChanged += (_, _) => RangeChanged();
            _rangeError.Text = fields.Texts["status.analysis.badReference"];
            _rangeError.FontSize = metrics.FontSizeSmall;
            _rangeError.Themed(TextBlock.ForegroundProperty, Palette.Keys.Danger);
            Children.Add(fields.Label("chart.range"));
            Children.Add(RangeRow(metrics));
            Children.Add(_rangeError);
        }
        _shownRange = RangeText;

        _layout = fields.Choice("chart.picker.data", ["chart.series.inColumns", "chart.series.inRows"], () => Apply("layout"));
        _layout.SelectedIndex = settings.SeriesInColumns ? 0 : 1;
        _layout.IsEnabled = source.DataLayoutEditable;
        _header = fields.Check("chart.firstRowIsHeader", () => Apply("header"));
        _header.IsChecked = settings.FirstRowIsHeader;
        _header.IsEnabled = source.DataLayoutEditable;
        Children.Add(fields.Field("chart.picker.data", _layout));
        Children.Add(_header);

        if (source.SeriesRanges is { } editing && (settings.SourceRange is not null || settings.SeriesSources is not null))
        {
            _seriesRanges = new ChartSeriesRanges(editing, fields.Texts, metrics);
            _seriesRanges.Show(settings, binding.Data(settings), perSeries: true);
            _seriesRanges.Edited += (_, _) => Apply("series");
            Children.Add(fields.Label("chart.seriesRanges"));
            Children.Add(_seriesRanges);
        }
        _ready = true;
    }

    private string RangeText => (_range.Text ?? string.Empty).Trim();

    private bool RangeValid =>
        (_binding.Source.RangeValidator is not { } validate || _binding.Settings.SourceRange is null || _seriesRanges?.PerSeries == true || validate(RangeText))
        && _seriesRanges?.Valid != false;

    private void RangeChanged()
    {
        if (RangeText == _shownRange) return;
        _shownRange = RangeText;
        if (_seriesRanges is not null && (_binding.Source.RangeValidator?.Invoke(RangeText) ?? false))
            _seriesRanges.Show(Edited(_binding.Settings) with { SeriesSources = null }, _binding.Data(_binding.Settings), perSeries: false);
        Apply("range");
    }

    private ChartSettings Edited(ChartSettings current) => current with
    {
        SeriesInColumns = _layout.SelectedIndex != 1,
        FirstRowIsHeader = _header.IsChecked == true,
        SourceRange = current.SourceRange is null || _binding.Source.RangeValidator is null ? current.SourceRange : RangeText,
        SeriesSources = _seriesRanges is null ? current.SeriesSources : _seriesRanges.Sources,
    };

    private void Apply(string field)
    {
        if (!_ready) return;
        var valid = RangeValid;
        _rangeError.IsVisible = !valid;
        if (valid) _binding.Change($"data.{field}", Edited);
    }

    private Control RangeRow(DesignTokens.Metrics metrics)
    {
        if (_binding.Source.RangePicker is not { } picker || _binding.Source.RangeValidator is not { } validator) return _range;
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = metrics.SpacingSmall };
        var pick = new PulseOffice.UI.Controls.References.ReferencePickButton(picker, _fields.Texts, metrics);
        pick.Click += async (_, _) =>
        {
            var chosen = await picker.PickAsync(new PulseOffice.UI.Controls.References.ReferencePickRequest(
                _fields.Texts["chart.range"], RangeText, validator)).ConfigureAwait(true);
            if (chosen is not null) _range.Text = chosen;
            _range.Focus();
        };
        Grid.SetColumn(pick, 1);
        row.Children.Add(_range);
        row.Children.Add(pick);
        return row;
    }
}
