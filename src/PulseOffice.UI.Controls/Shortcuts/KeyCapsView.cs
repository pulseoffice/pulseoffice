using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using PulseOffice.UI.Commands.Shortcuts;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Shortcuts;

public sealed class KeyCapsView : StackPanel
{
    public KeyCapsView(string? gesture, IGestureNotation notation)
    {
        ArgumentNullException.ThrowIfNull(notation);

        this.HoldsCode();
        Orientation = Orientation.Horizontal;
        Spacing = 3;
        VerticalAlignment = VerticalAlignment.Center;

        Keys = notation.Keys(gesture);

        foreach (var key in Keys)
        {
            var cap = new Border
            {
                Padding = new Thickness(5, 0),
                CornerRadius = new CornerRadius(4),
                BorderThickness = new Thickness(1, 1, 1, 2),
                Child = new TextBlock
                {
                    Text = key,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                }.Sized(TextBlock.FontSizeProperty, m => m.FontSize - 2).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary),
            }
                .Sized(Border.MinWidthProperty, m => m.IconSize + 2)
                .Sized(Border.HeightProperty, m => m.IconSize + 2);
            cap.Classes.Add("keycap");
            cap.Themed(Border.BackgroundProperty, Palette.Keys.SurfaceRaised)
                .Themed(Border.BorderBrushProperty, Palette.Keys.BorderStrong);
            Children.Add(cap);
        }

        AutomationProperties.SetName(this, notation.Display(gesture));
    }

    public IReadOnlyList<string> Keys { get; }
}
