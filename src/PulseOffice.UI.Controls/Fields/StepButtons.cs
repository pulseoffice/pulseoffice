using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Fields;

public sealed class StepButtons : Border
{
    private const double ButtonWidth = 20;
    private const double ChevronSize = 9;

    private readonly DesignTokens.Metrics _metrics;

    public StepButtons(DesignTokens.Metrics metrics, Action<int> step, string? increaseName = null, string? decreaseName = null)
    {
        ArgumentNullException.ThrowIfNull(step);
        _metrics = metrics;
        BorderThickness = new Thickness(1, 0, 0, 0);
        Child = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Stretch,
            Children =
            {
                Button(InterfaceGlyphs.ChevronUp, increaseName, () => step(1)),
                Button(InterfaceGlyphs.ChevronDown, decreaseName, () => step(-1)),
            },
        };
        this.Themed(BorderBrushProperty, Palette.Keys.Border);
    }

    private Button Button(IconGeometry chevron, string? name, Action run)
    {
        var button = new Button
        {
            Width = ButtonWidth,
            Height = (_metrics.ControlHeight - 2) / 2,
            Padding = new Thickness(0),
            CornerRadius = new CornerRadius(0),
            BorderThickness = new Thickness(0),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            Focusable = false,
            Content = new IconView(chevron, ChevronSize).Themed(IconView.ForegroundProperty, Palette.Keys.TextSecondary),
        };
        button.Classes.Add("ribbon");
        if (name is { Length: > 0 }) AutomationProperties.SetName(button, name);
        button.Click += (_, _) => run();
        return button;
    }
}
