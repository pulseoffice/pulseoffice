using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Dialogs;

public sealed class StepStrip : UserControl
{
    public StepStrip(IReadOnlyList<string> steps, int current, string accessibleFormat, Action<int>? go = null, bool wrap = false)
    {
        ArgumentNullException.ThrowIfNull(steps);
        Steps = steps;
        Current = Math.Clamp(current, 0, steps.Count - 1);
        Panel row = wrap
            ? new WrapPanel { Orientation = Orientation.Horizontal }.Sized(WrapPanel.ItemSpacingProperty, m => m.SpacingSmall).Sized(WrapPanel.LineSpacingProperty, m => m.SpacingSmall)
            : new StackPanel { Orientation = Orientation.Horizontal }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);
        for (var index = 0; index < steps.Count; index++)
        {
            if (index > 0)
                row.Children.Add(new Border { Height = 1, VerticalAlignment = VerticalAlignment.Center }.Sized(Border.WidthProperty, m => m.Scaled(24))
                    .Themed(Border.BackgroundProperty, index <= Current ? "PulseAccent" : Palette.Keys.Border));

            var done = index < Current;
            var active = index == Current;
            var dot = new Border
            {
                CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(1.5),
                Child = new TextBlock
                {
                    Text = done ? "✓" : (index + 1).ToString(System.Globalization.CultureInfo.CurrentCulture),
                    FontWeight = FontWeight.SemiBold,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall).Themed(TextBlock.ForegroundProperty, active || done ? "PulseAccentText" : Palette.Keys.TextSecondary),
            }.Sized(Border.HeightProperty, m => m.Scaled(20)).Sized(Border.WidthProperty, m => m.Scaled(20)).Themed(Border.BorderBrushProperty, active || done ? "PulseAccent" : Palette.Keys.Border)
             .Themed(Border.BackgroundProperty, active ? "PulseAccentSubtle" : Palette.Keys.Surface);

            var label = new TextBlock
            {
                Text = steps[index],
                FontWeight = active ? FontWeight.SemiBold : FontWeight.Normal,
                VerticalAlignment = VerticalAlignment.Center,
            }.Sized(TextBlock.FontSizeProperty, m => m.FontSize).Themed(TextBlock.ForegroundProperty, active ? Palette.Keys.TextPrimary : Palette.Keys.TextSecondary);

            var face = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { dot, label } };
            if (go is null || !done)
            {
                row.Children.Add(face);
                continue;
            }

            var target = index;
            var back = new Button { Content = face, Padding = new Thickness(2), Background = Brushes.Transparent, BorderThickness = new Thickness(0) };
            back.Classes.Add("dialogQuiet");
            AutomationProperties.SetName(back, steps[index]);
            back.Click += (_, _) => go(target);
            row.Children.Add(back);
        }

        AutomationProperties.SetName(this, string.Format(System.Globalization.CultureInfo.CurrentCulture, accessibleFormat, Current + 1, steps.Count, steps[Current]));
        Content = new Border { Child = row }.Sized(Border.PaddingProperty, m => new Thickness(0, 0, 0, m.SpacingMedium));
    }

    public IReadOnlyList<string> Steps { get; }

    public int Current { get; }
}

public sealed class SteppedDialog : UserControl, IDialogContent, IDialogFooterOwner, IDialogSizeHint
{
    private readonly Control _inner;

    public SteppedDialog(StepStrip strip, Control inner, string? nextLabel = null)
    {
        Strip = strip ?? throw new ArgumentNullException(nameof(strip));
        _inner = inner ?? throw new ArgumentNullException(nameof(inner));
        if (nextLabel is not null && strip.Current < strip.Steps.Count - 1 && inner is FormPromptView form) form.ConfirmLabel = nextLabel;
        if (inner is IDialogContent content) content.Completed += (_, value) => Completed?.Invoke(this, value);
        Content = new StackPanel { Children = { strip, inner } };
    }

    public event EventHandler<object?>? Completed;

    public StepStrip Strip { get; }

    public Control? Footer => (_inner as IDialogFooterOwner)?.Footer;

    public double? PreferredWidth => (_inner as IDialogSizeHint)?.PreferredWidth;

    public bool CanClose => _inner is not IDialogContent content || content.CanClose;

    public void CloseRefused() => (_inner as IDialogContent)?.CloseRefused();
}
