using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Loading;

public sealed class DocumentLoadingView : UserControl
{
    private readonly TextBlock _stage;
    private readonly ProgressBar _bar;
    private readonly Button _cancel;

    public DocumentLoadingView(string title, string cancelText, Color accent)
    {
        var heading = new TextBlock
        {
            Text = title,
            FontWeight = FontWeight.SemiBold,
            TextTrimming = TextTrimming.CharacterEllipsis,
            HorizontalAlignment = HorizontalAlignment.Center,
        }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeHeading + 2).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextPrimary);

        _stage = new TextBlock
        {
            TextTrimming = TextTrimming.CharacterEllipsis,
            HorizontalAlignment = HorizontalAlignment.Center,
        }.Sized(TextBlock.FontSizeProperty, m => m.FontSize).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);

        _bar = new ProgressBar
        {
            Minimum = 0,
            Maximum = 1,
            Height = 6,
            MinHeight = 6,
            CornerRadius = new CornerRadius(3),
            Foreground = new SolidColorBrush(accent),
        }.Sized(ProgressBar.WidthProperty, m => m.Scaled(320));
        AutomationProperties.SetName(_bar, title);

        _cancel = new Button { Content = cancelText, HorizontalAlignment = HorizontalAlignment.Center };
        _cancel.Click += (_, _) => Cancel();

        Content = new StackPanel
        {
            Spacing = 12,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { heading, _stage, _bar, _cancel },
        }.Sized(StackPanel.MaxWidthProperty, m => m.Scaled(420));
        this.Themed(BackgroundProperty, Palette.Keys.Canvas);
    }

    public string StageText => _stage.Text ?? string.Empty;

    public double Progress => _bar.Value;

    public bool IsCancelling => !_cancel.IsEnabled;

    public event EventHandler? CancelRequested;

    public void Show(string stage, double progress)
    {
        _stage.Text = stage;
        _bar.Value = Math.Clamp(progress, 0, 1);
    }

    public void Cancel()
    {
        _cancel.IsEnabled = false;
        CancelRequested?.Invoke(this, EventArgs.Empty);
    }
}
