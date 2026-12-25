using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using PulseOffice.Localization;
using PulseOffice.UI.Theming;

namespace PulseOffice.Desktop.Startup;

public sealed class SplashStartupLaunch(
    IStartupPreferencesReader preferences,
    PulseOffice.UI.Controls.Fonts.IInterfaceFontFallbacks fonts,
    PulseOffice.Updates.IInstalledVersion version,
    IStartupStepWeights weights,
    ILogger logger,
    long startedAt) : IStartupLaunch
{
    private static readonly Uri MarkSource = new("avares://PulseOffice/Assets/icon.png");

    private const int MarkPixels = 144;

    private TextCatalog? _texts;
    private SplashWindow? _window;

    public bool Stepped => true;

    public IStartupProgress Begin(Application application)
    {
        var chosen = preferences.Read();
        using (var theme = new ThemeService(application))
        {
            theme.Apply(chosen.Theme);
            Palette.Apply(application, theme.Variant);
        }
        _texts = new TextCatalog(chosen.Language);
        fonts.Use(_texts.Language.Tag);
        new InterfaceDirection(application, PulseOffice.Foundation.Languages.LanguageTable.Shared).Use(_texts.Language.Tag);
        _window = new SplashWindow(_texts, version.Current.ToString(), Mark());
        var progress = new WeightedStartupProgress(weights, _window, TimeProvider.System, logger, startedAt);
        _window.Show(0, StartupStep.Services);
        _window.Show();
        logger.LogInformation("Splash shown {Elapsed} ms after the process started",
            TimeProvider.System.GetElapsedTime(startedAt).TotalMilliseconds);
        return progress;
    }

    public async Task YieldAsync()
    {
        if (_window is null) return;
        var frame = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _window.RequestAnimationFrame(_ => frame.TrySetResult());
        await Task.WhenAny(frame.Task, Task.Delay(FrameWait));
        await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
    }

    private static readonly TimeSpan FrameWait = TimeSpan.FromMilliseconds(100);

    public void Contribute(IServiceCollection services)
    {
        if (_texts is { } texts) services.Replace(ServiceDescriptor.Singleton<ITextCatalog>(texts));
    }

    private Bitmap? Mark()
    {
        try
        {
            using var stream = AssetLoader.Open(MarkSource);
            return Bitmap.DecodeToWidth(stream, MarkPixels);
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or ArgumentException)
        {
            logger.LogWarning(ex, "Splash mark could not be loaded");
            return null;
        }
    }
}
