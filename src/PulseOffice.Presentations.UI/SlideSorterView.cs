using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.Presentations.UI;

public sealed class SlideSorterView : UserControl
{
    private const double WheelStep = 20;

    private readonly Slider _size;

    public SlideSorterView(SlideSorterStrip strip, DesignTokens.Metrics metrics, string sizeLabel, IDeckPaneSizes sizes)
    {
        ArgumentNullException.ThrowIfNull(strip);
        ArgumentNullException.ThrowIfNull(sizes);

        _size = new Slider
        {
            Minimum = DeckPaneSettings.SmallestSlide,
            Maximum = DeckPaneSettings.LargestSlide,
            SmallChange = WheelStep,
            LargeChange = WheelStep * 2,
            Value = sizes.SorterSlide,
            Width = 180,
            VerticalAlignment = VerticalAlignment.Center,
        };
        AutomationProperties.SetName(_size, sizeLabel);
        _size.ValueChanged += (_, _) =>
        {
            sizes.SorterSlide = _size.Value;
            foreach (var frame in strip.Frames) frame.Width = _size.Value;
        };

        var scroll = new ScrollViewer
        {
            Content = strip.Panel,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
        }.Themed(BackgroundProperty, Palette.Keys.Canvas);
        scroll.AddHandler(PointerWheelChangedEvent, OnWheel, RoutingStrategies.Tunnel);

        var label = new TextBlock
        {
            Text = sizeLabel,
            FontSize = metrics.FontSizeSmall,
            VerticalAlignment = VerticalAlignment.Center,
        }.Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);
        var bar = new Border
        {
            Padding = new Thickness(metrics.SpacingMedium, 0),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Child = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Spacing = metrics.SpacingMedium,
                Children = { label, _size },
            },
        }.Themed(Border.BackgroundProperty, Palette.Keys.Surface).Themed(Border.BorderBrushProperty, Palette.Keys.Border);

        var layout = new Grid { RowDefinitions = new RowDefinitions("*,Auto") };
        Grid.SetRow(bar, 1);
        layout.Children.Add(scroll);
        layout.Children.Add(bar);
        Content = layout;
    }

    public double SlideWidth
    {
        get => _size.Value;
        set => _size.Value = value;
    }

    private void OnWheel(object? sender, PointerWheelEventArgs e)
    {
        if ((e.KeyModifiers & (KeyModifiers.Control | KeyModifiers.Meta)) == 0) return;
        _size.Value += Math.Sign(e.Delta.Y) * WheelStep;
        e.Handled = true;
    }
}
