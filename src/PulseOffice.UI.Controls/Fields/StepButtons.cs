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

    public const string IncreaseRole = "stepIncrease";

    public const string DecreaseRole = "stepDecrease";

    public StepButtons(Action<int> step, string? increaseName = null, string? decreaseName = null)
    {
        ArgumentNullException.ThrowIfNull(step);
        BorderThickness = new Thickness(1, 0, 0, 0);
        Child = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Stretch,
            Children =
            {
                Button(InterfaceGlyphs.ChevronUp, IncreaseRole, increaseName, () => step(1)),
                Button(InterfaceGlyphs.ChevronDown, DecreaseRole, decreaseName, () => step(-1)),
            },
        }.Sized(StackPanel.OrientationProperty, m => SideBySide(m) ? Orientation.Horizontal : Orientation.Vertical);
        this.Themed(BorderBrushProperty, Palette.Keys.Border);
    }

    private static bool SideBySide(DesignTokens.Metrics metrics) => metrics.TargetHeight >= TouchTargetHeight;

    private const double TouchTargetHeight = 40;

    private Button Button(IconGeometry chevron, string role, string? name, Action run)
    {
        var button = new Button
        {
            Padding = new Thickness(0),
            CornerRadius = new CornerRadius(0),
            BorderThickness = new Thickness(0),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            Focusable = false,
            Content = new IconView(chevron, m => m.IconOf(ChevronSize)).Themed(IconView.ForegroundProperty, Palette.Keys.TextSecondary),
        }.Sized(Avalonia.Controls.Button.WidthProperty, m => SideBySide(m) ? m.ControlHeight - 8 : m.IconOf(ButtonWidth))
            .Sized(Avalonia.Controls.Button.HeightProperty, m => SideBySide(m) ? m.ControlHeight - 2 : (m.ControlHeight - 2) / 2);
        button.Classes.Add("ribbon");
        button.Classes.Add(role);
        if (name is { Length: > 0 }) AutomationProperties.SetName(button, name);
        button.Click += (_, _) => run();
        return button;
    }
}
