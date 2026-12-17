using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using PulseOffice.Localization;
using PulseOffice.UI.Theming;

namespace PulseOffice.Desktop.Startup;

public sealed class SplashWindow : Window, IStartupProgressDisplay
{
    private readonly ProgressBar _bar;
    private readonly TextBlock _status;
    private readonly ITextCatalog _texts;

    public SplashWindow(ITextCatalog texts, string version, Bitmap? mark)
    {
        _texts = texts;
        Title = "PulseOffice";
        Width = 440;
        Height = 260;
        CanResize = false;
        ShowInTaskbar = false;
        WindowDecorations = WindowDecorations.None;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        this[!BackgroundProperty] = new Avalonia.Markup.Xaml.MarkupExtensions.DynamicResourceExtension(Palette.Keys.SurfaceRaised);

        _status = new TextBlock
        {
            FontSize = 12,
            TextTrimming = TextTrimming.CharacterEllipsis,
            [!TextBlock.ForegroundProperty] = new Avalonia.Markup.Xaml.MarkupExtensions.DynamicResourceExtension(Palette.Keys.TextSecondary),
        };
        _bar = new ProgressBar
        {
            Minimum = 0,
            Maximum = 1,
            Height = 6,
            MinHeight = 6,
            CornerRadius = new CornerRadius(3),
            Foreground = new SolidColorBrush(Color.Parse(DesignTokens.ShellAccent)),
        };

        var name = new TextBlock
        {
            Text = "PulseOffice",
            FontSize = 26,
            FontWeight = FontWeight.SemiBold,
            [!TextBlock.ForegroundProperty] = new Avalonia.Markup.Xaml.MarkupExtensions.DynamicResourceExtension(Palette.Keys.TextPrimary),
        };
        var versionText = new TextBlock
        {
            Text = texts.Format("startup.version", version),
            FontSize = 12,
            [!TextBlock.ForegroundProperty] = new Avalonia.Markup.Xaml.MarkupExtensions.DynamicResourceExtension(Palette.Keys.TextSecondary),
        };

        var heading = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 16,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new Image { Source = mark, Width = 72, Height = 72 },
                new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 2, Children = { name, versionText } },
            },
        };

        var layout = new DockPanel { Margin = new Thickness(32, 28) };
        var footer = new StackPanel { Spacing = 10, Children = { _status, _bar } };
        DockPanel.SetDock(footer, Dock.Bottom);
        layout.Children.Add(footer);
        layout.Children.Add(heading);

        Content = new Border
        {
            BorderThickness = new Thickness(1),
            [!Border.BorderBrushProperty] = new Avalonia.Markup.Xaml.MarkupExtensions.DynamicResourceExtension(Palette.Keys.Border),
            Child = layout,
        };
    }

    public double Fraction => _bar.Value;

    public string Status => _status.Text ?? string.Empty;

    public void Show(double fraction, StartupStep step)
    {
        _bar.Value = Math.Clamp(fraction, 0, 1);
        _status.Text = _texts[StatusKey(step)];
    }

    void IStartupProgressDisplay.Close() => Close();

    public static string StatusKey(StartupStep step) => step switch
    {
        StartupStep.Services => "startup.step.services",
        StartupStep.Settings => "startup.step.settings",
        StartupStep.ShellCommands => "startup.step.shellCommands",
        StartupStep.FolioCommands => "startup.step.folio",
        StartupStep.DeckCommands => "startup.step.deck",
        StartupStep.LedgerCommands => "startup.step.ledger",
        StartupStep.MainWindow => "startup.step.mainWindow",
        _ => "startup.step.firstFrame",
    };
}
