using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using PulseOffice.UI.Theming;

namespace PulseOffice.Desktop.Startup;

public sealed class SplashWindow : Window, IStartupProgressDisplay
{
    private readonly SplashProgressTrack _bar;
    private readonly TextBlock _status;
    private readonly ITextCatalog _texts;

    public SplashWindow(ITextCatalog texts, string version, Bitmap? mark)
    {
        _texts = texts;
        Title = "PulseOffice";
        Width = 640;
        Height = 380;
        CanResize = false;
        ShowInTaskbar = false;
        WindowDecorations = WindowDecorations.None;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = new SolidColorBrush(Color.Parse(DesignTokens.SplashNight));
        var accent = Color.Parse(DesignTokens.ShellAccent);

        var backdrop = new SplashBackdrop();
        var glow = new Ellipse
        {
            Width = 220,
            Height = 220,
            Fill = new RadialGradientBrush
            {
                GradientStops =
                {
                    new GradientStop(Color.FromArgb(150, accent.R, accent.G, accent.B), 0),
                    new GradientStop(Color.FromArgb(0, accent.R, accent.G, accent.B), 1),
                },
            },
            IsHitTestVisible = false,
        };
        var logo = new Panel
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            Children =
            {
                glow,
                new Image { Source = mark, Width = 104, Height = 104, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
            },
        };

        var name = new TextBlock
        {
            Text = "PulseOffice",
            FontSize = 38,
            FontWeight = FontWeight.Light,
            LetterSpacing = 1.5,
            HorizontalAlignment = HorizontalAlignment.Center,
            Foreground = Brushes.White,
        };
        var modules = new TextBlock
        {
            Text = string.Join("  ·  ", ModuleIdentity.All.Select(module => module.BrandName)),
            FontSize = 13,
            LetterSpacing = 2,
            HorizontalAlignment = HorizontalAlignment.Center,
            Foreground = new SolidColorBrush(Color.FromArgb(170, 255, 255, 255)),
        };
        var versionText = new TextBlock
        {
            Text = texts.Format("startup.version", version),
            FontSize = 11,
            HorizontalAlignment = HorizontalAlignment.Right,
            Foreground = new SolidColorBrush(Color.FromArgb(120, 255, 255, 255)),
        };
        _status = new TextBlock
        {
            FontSize = 12,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Foreground = new SolidColorBrush(Color.FromArgb(190, 255, 255, 255)),
        };
        _bar = new SplashProgressTrack { Height = 4 };

        backdrop.Ticked += (_, _) =>
        {
            glow.Opacity = 0.55 + 0.45 * backdrop.Breath;
            _bar.Advance();
        };

        var statusRow = new DockPanel();
        DockPanel.SetDock(versionText, Dock.Right);
        statusRow.Children.Add(versionText);
        statusRow.Children.Add(_status);

        var centre = new StackPanel
        {
            Spacing = 6,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 0, 40),
            Children = { logo, name, modules },
        };
        var footer = new StackPanel
        {
            Spacing = 10,
            Margin = new Thickness(40, 0, 40, 28),
            VerticalAlignment = VerticalAlignment.Bottom,
            Children = { statusRow, _bar },
        };

        Content = new Border
        {
            BorderThickness = new Thickness(1),
            BorderBrush = new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)),
            ClipToBounds = true,
            Child = new Panel { Children = { backdrop, centre, footer } },
        };
    }

    public double Fraction => _bar.Target;

    public string Status => _status.Text ?? string.Empty;

    public void Show(double fraction, StartupStep step)
    {
        _bar.Target = Math.Clamp(fraction, 0, 1);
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
