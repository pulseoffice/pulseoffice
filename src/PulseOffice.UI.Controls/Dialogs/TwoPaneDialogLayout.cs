using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Dialogs;

public sealed class TwoPaneDialogLayout : UserControl
{
    private readonly Grid _grid;
    private readonly StackPanel _settings;
    private readonly Border _previewHost;
    private Control _settingsHost;
    private readonly TextBlock _explanation;
    private readonly ContentControl _header;
    private readonly List<DialogSection> _sections = [];
    private bool? _previewBelow;

    public TwoPaneDialogLayout()
    {

        _explanation = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            IsVisible = false,
        }.Sized(TextBlock.FontSizeProperty, m => m.FontSize).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);

        _header = new ContentControl { Content = _explanation }.Sized(ContentControl.MarginProperty, m => new Thickness(0, 0, 0, m.SpacingLarge));

        _settings = new StackPanel().Sized(StackPanel.SpacingProperty, m => m.SpacingLarge);
        _settingsHost = _settings;
        Grid.SetIsSharedSizeScope(_settings, true);

        _previewHost = new Border
        {
            IsVisible = false,
            BorderThickness = new Thickness(1),
            VerticalAlignment = VerticalAlignment.Top,
        }
            .Sized(Border.CornerRadiusProperty, m => new CornerRadius(m.RadiusTight))
            .Sized(Border.PaddingProperty, m => new Thickness(m.SpacingMedium))
        .Themed(Border.BackgroundProperty, Palette.Keys.SurfaceSunken)
        .Themed(Border.BorderBrushProperty, Palette.Keys.Border);

        _grid = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,Auto,Auto"),
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
        };
        Grid.SetColumnSpan(_header, 2);
        Grid.SetRow(_settings, 1);
        _grid.Children.Add(_header);
        _grid.Children.Add(_settings);
        _grid.Children.Add(_previewHost);

        PlacePreview(below: false);
        ShowHeader();
        Content = new DialogScroller(_grid);
    }

    private void ShowHeader() => _header.IsVisible = _header.Content is Control content && (content != _explanation || _explanation.IsVisible);

    public string? Explanation
    {
        get => _explanation.Text;
        set
        {
            _explanation.Text = value;
            _explanation.IsVisible = !string.IsNullOrEmpty(value);
            ShowHeader();
        }
    }

    public Control? Header
    {
        get => _header.Content as Control;
        set
        {
            _header.Content = value ?? _explanation;
            ShowHeader();
        }
    }

    public Control? Preview
    {
        get => _previewHost.Child;
        set
        {
            _previewHost.Child = value;
            _previewHost.IsVisible = value is not null;
            _grid.Sized(Grid.ColumnSpacingProperty, m => value is null || IsPreviewBelow ? 0 : m.SpacingLarge);
        }
    }

    public void ScrollSettings(double tallest)
    {
        if (_settingsHost != _settings) return;
        _grid.Children.Remove(_settings);
        _settingsHost = new DialogScroller(_settings) { MaxHeight = tallest };
        Grid.SetRow(_settingsHost, 1);
        _grid.RowDefinitions[1].Height = GridLength.Star;
        _grid.Children.Add(_settingsHost);
        PlacePreview(IsPreviewBelow);
    }

    public Border PreviewHost => _previewHost;

    public IReadOnlyList<DialogSection> Sections => _sections;

    public bool IsPreviewBelow => _previewBelow == true;

    public DialogSection AddSection(string? title)
    {
        var section = new DialogSection(title);
        return AddSection(section);
    }

    public DialogSection AddSection(DialogSection section)
    {
        ArgumentNullException.ThrowIfNull(section);
        _sections.Add(section);
        _settings.Children.Add(section);
        return section;
    }

    public double LabelColumnWidth => _sections.SelectMany(section => section.Rows).Select(row => row.LabelColumnWidth).DefaultIfEmpty(0).Max();

    public void AlignLabels(double width)
    {
        foreach (var row in _sections.SelectMany(section => section.Rows)) row.LabelColumnMinimum = width;
    }

    public double SuggestedWidth
    {
        get
        {
            var label = _sections.Count == 0 ? 0 : _sections.Max(section => section.LabelWidth);
            var settings = _sections.Count == 0 ? 0 : _sections.Max(section => section.SuggestedWidth(label));
            if (_sections.Any(section => section.Rows.Any(row => row.Label is not null))) settings = Math.Max(settings, DialogLayoutMeasures.StackRowsUnder + 1);
            var width = settings + (Preview is null ? 0 : InterfaceMetrics.GetCurrent(this).SpacingLarge + PreviewWidth);
            return Math.Clamp(width + DialogLayoutMeasures.ChromeAllowance, DialogLayoutMeasures.MinimumDialogWidth, DialogLayoutMeasures.MaximumDialogWidth);
        }
    }

    private double PreviewFrame => 2 * InterfaceMetrics.GetCurrent(this).SpacingMedium + 2;

    private double PreviewWidth
    {
        get
        {
            if (Preview is not { } preview) return 0;
            if (!double.IsNaN(preview.Width)) return preview.Width + PreviewFrame;
            preview.Measure(new Size(DialogLayoutMeasures.PreviewWidth * 1.5, double.PositiveInfinity));
            return Math.Max(DialogLayoutMeasures.PreviewWidth, preview.DesiredSize.Width + PreviewFrame);
        }
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        PlacePreview(!double.IsInfinity(availableSize.Width) && availableSize.Width < DialogLayoutMeasures.PreviewBelowUnder * InterfaceMetrics.GetCurrent(this).DialogScale);
        return base.MeasureOverride(availableSize);
    }

    private void PlacePreview(bool below)
    {
        if (_previewBelow == below) return;
        _previewBelow = below;

        Grid.SetRow(_previewHost, below ? 2 : 1);
        Grid.SetColumn(_previewHost, below ? 0 : 1);
        Grid.SetColumnSpan(_settingsHost, below ? 2 : 1);
        Grid.SetColumnSpan(_previewHost, below ? 2 : 1);
        _grid.Sized(Grid.ColumnSpacingProperty, m => below || Preview is null ? 0 : m.SpacingLarge);
        _previewHost.Sized(Border.MarginProperty, m => below ? new Thickness(0, m.SpacingLarge, 0, 0) : default);
        _previewHost.Sized(Border.MaxWidthProperty, m => below ? double.PositiveInfinity : m.Scaled(DialogLayoutMeasures.PreviewWidth * 1.5));
    }
}
