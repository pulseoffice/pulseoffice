using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;
using Avalonia.Markup.Xaml;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using PulseOffice.Desktop.Composition;
using PulseOffice.Desktop.Startup;
using PulseOffice.Foundation.Modules;
using PulseOffice.Settings;
using PulseOffice.Sheets.UI;
using PulseOffice.Localization;
using PulseOffice.Shell;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Theming;

namespace PulseOffice.Desktop;

public partial class App : Application
{
    private ServiceProvider? _services;

    private bool _closing;

    public ILoggerFactory? LoggerFactory { get; set; }

    public PulseOffice.Diagnostics.ILogDetail? LogDetail { get; set; }

    public PulseOffice.Platform.IInstanceArrivalSink? InstanceArrivals { get; set; }

    public PulseOffice.UI.Controls.Fonts.FontFamilyMappingTable FontMappings { get; set; } = new();

    public PulseOffice.UI.Controls.Fonts.InterfaceFontFallbacks FontFallbacks { get; set; } = new();

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public IStartupLaunch Launch { get; set; } =
        new ImmediateStartupLaunch(Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance, System.Diagnostics.Stopwatch.GetTimestamp());

    private readonly TaskCompletionSource<PulseOffice.Shell.IDocumentArrivals> _arrivalsReady =
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    public override void OnFrameworkInitializationCompleted()
    {
        base.OnFrameworkInitializationCompleted();
        if (ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop) return;

        if (this.TryGetFeature<IActivatableLifetime>() is { } activation)
            activation.Activated += async (_, args) =>
            {
                if (args is not FileActivatedEventArgs files) return;
                var arrivals = await _arrivalsReady.Task;
                await arrivals.OpenActivatedAsync(files.Files.Select(file => file.TryGetLocalPath()));
            };

        var watchdog = new StartupWatchdog(
            Launch.Begin(this), new DispatcherThreadProbe(), TimeProvider.System, StartupLogger);
        watchdog.Start();
        IStartupProgress progress = watchdog;
        var composing = ComposeAsync(desktop, progress);
        if (Launch.Stepped) Avalonia.Threading.Dispatcher.UIThread.Post(async () => await composing);
        else composing.GetAwaiter().GetResult();
    }

    private async Task ComposeAsync(IClassicDesktopStyleApplicationLifetime desktop, IStartupProgress progress)
    {
        try
        {
            progress.Enter(StartupStep.Services);
            await Launch.YieldAsync();
            _services = Launch.Stepped ? await Task.Run(BuildServices) : BuildServices();
            progress.Enter(StartupStep.Settings);
            await Launch.YieldAsync();
            var startup = new ShellStartup(_services);
            startup.ApplySettings(LogDetail);
            var composition = new ShellComposition(_services);
            var registry = composition.Start();
            foreach (var stage in composition.Stages)
            {
                progress.Enter(stage.Step);
                await Launch.YieldAsync();
                stage.Register(registry);
            }
            startup.StartServices(registry);
            Avalonia.Threading.Dispatcher.UIThread.Post(() => ReportMissingTexts(registry), Avalonia.Threading.DispatcherPriority.Background);
            progress.Enter(StartupStep.MainWindow);
            await Launch.YieldAsync();
            var window = ComposeMainWindow(desktop, registry, startup);
            progress.Enter(StartupStep.FirstFrame);
            await Launch.YieldAsync();
            desktop.MainWindow = window;
            WatchFirstFrame(window, progress, startup);
            if (Launch.Stepped) window.Show();
        }
        catch (Exception ex)
        {
            Fail(ex, progress);
            throw;
        }
    }

    private static void Fail(Exception ex, IStartupProgress progress)
    {
        PulseOffice.Diagnostics.LogConfiguration.WriteCrash(
            ex, "App.OnFrameworkInitializationCompleted", terminating: true);
        progress.Abandon();
    }

    private void WatchFirstFrame(Avalonia.Controls.Window window, IStartupProgress progress, ShellStartup startup)
    {
        window.Opened += (_, _) => window.RequestAnimationFrame(_ => window.RequestAnimationFrame(_ =>
        {
            progress.Finish();
            var loaded = AppDomain.CurrentDomain.GetAssemblies().Select(assembly => assembly.GetName().Name).Order(StringComparer.Ordinal).ToList();
            StartupLogger.LogInformation("Assemblies loaded at the first frame: {Count}: {Names}", loaded.Count, string.Join(", ", loaded));
            startup.StartAfterFirstFrame();
            window.Activate();
        }));
    }

    private ILogger StartupLogger =>
        (LoggerFactory ?? Microsoft.Extensions.Logging.Abstractions.NullLoggerFactory.Instance).CreateLogger("PulseOffice.Desktop.Startup");

    private ServiceProvider BuildServices()
    {
        var logger = StartupLogger;
        var started = System.Diagnostics.Stopwatch.GetTimestamp();
        var loads = 0;
        var assembliesBefore = AppDomain.CurrentDomain.GetAssemblies().Length;
        void Counted(object? sender, AssemblyLoadEventArgs args) => Interlocked.Increment(ref loads);
        AppDomain.CurrentDomain.AssemblyLoad += Counted;
        try
        {
            logger.LogInformation("Services: building on thread {Thread} (pool: {Pool}), {Assemblies} assemblies loaded",
                Environment.CurrentManagedThreadId, Thread.CurrentThread.IsThreadPoolThread, assembliesBefore);
            var services = ServiceConfiguration.Register(
                this, LoggerFactory ?? Microsoft.Extensions.Logging.Abstractions.NullLoggerFactory.Instance, FontMappings);
            services.Replace(ServiceDescriptor.Singleton<PulseOffice.UI.Controls.Fonts.IInterfaceFontFallbacks>(new PulseOffice.UI.Controls.Fonts.HeadingFaceFallbacks(FontFallbacks)));
            Launch.Contribute(services);
            logger.LogInformation("Services: {Count} registrations built in {Elapsed} ms, {Loads} assemblies loaded meanwhile",
                services.Count, System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds, Volatile.Read(ref loads));
            var built = System.Diagnostics.Stopwatch.GetTimestamp();
            var provider = services.BuildServiceProvider(ServiceConfiguration.StartupProviderOptions);
            logger.LogInformation("Services: provider built in {Elapsed} ms, {Loads} assemblies loaded in the whole stage",
                System.Diagnostics.Stopwatch.GetElapsedTime(built).TotalMilliseconds, Volatile.Read(ref loads));
            return provider;
        }
        finally
        {
            AppDomain.CurrentDomain.AssemblyLoad -= Counted;
        }
    }

    private ShellWindow ComposeMainWindow(IClassicDesktopStyleApplicationLifetime desktop, CommandRegistry registry, ShellStartup startup)
    {
        var services = _services!;
        var window = services.GetRequiredService<ShellWindow>();
        startup.AttachWindow(window);
        services.GetRequiredService<PulseOffice.Desktop.Composition.TerminationSignals>().Watch();
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger<App>();

        var recovery = services.GetRequiredService<RecoveryCoordinator>();
        var arrivals = services.GetRequiredService<PulseOffice.Shell.IDocumentArrivals>();
        arrivals.ExpectStartup(desktop.Args ?? []);
        if (arrivals.StartupPending) window.HoldWelcome();
        _arrivalsReady.TrySetResult(arrivals);
        InstanceArrivals?.Attach(arguments => Avalonia.Threading.Dispatcher.UIThread.Post(async () =>
        {
            if (_closing) return;
            await arrivals.OpenAsync(arguments);
            var target = desktop.MainWindow ?? window;
            if (target.WindowState == Avalonia.Controls.WindowState.Minimized)
                target.WindowState = Avalonia.Controls.WindowState.Normal;
            target.Activate();
        }));
        window.Opened += async (_, _) =>
        {
            logger.LogInformation("Main window opened");
            _ = Task.Run(() => services.GetRequiredService<PulseOffice.Platform.ILegacyDesktopIntegrationCleanup>().RunOnceAsync());
            try
            {
                await recovery.OfferPendingAsync();
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                logger.LogError(ex, "Recovery offer failed");
            }
            services.GetRequiredService<PulseOffice.Desktop.Composition.UncleanExitNotice>().Show();
            var startupOpenedFiles = arrivals.StartupPending;
            try
            {
                await arrivals.OpenStartupAsync();
            }
            finally
            {
                window.ReleaseWelcome();
            }
            try
            {
                await services.GetRequiredService<PulseOffice.Shell.IWorkSessions>().OfferLastAsync(startupOpenedFiles);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                logger.LogError(ex, "Reopening the last work session failed");
            }
            try
            {
                await services.GetRequiredService<PulseOffice.Shell.Updates.IUpdateCoordinator>().CheckInBackgroundAsync();
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                logger.LogWarning(ex, "Background update check failed");
            }
        };

        var quit = services.GetRequiredService<QuitCoordinator>();
        var shutDown = new LifetimeQuitTarget(desktop);

        desktop.ShutdownRequested += (_, args) => quit.Intercept(args, shutDown);

        var exit = new ApplicationExit(services);
        desktop.Exit += (_, _) =>
        {
            _closing = true;
            startup.Surfaces.Stop();
            exit.Run();
        };
        return window;
    }

    private void ReportMissingTexts(CommandRegistry registry)
    {
        var texts = _services!.GetRequiredService<ITextCatalog>();

        var logger = _services!.GetRequiredService<ILoggerFactory>().CreateLogger<App>();

        var missingTitles = registry.All
            .Where(command => command.TitleOverride is null && !texts.Contains(command.TitleKey))
            .Select(command => command.Id.Value)
            .Order()
            .ToList();

        if (missingTitles.Count > 0)
            logger.LogWarning(
                "Commands without a translated title ({Count}): {Commands}",
                missingTitles.Count, string.Join(", ", missingTitles));

        var unplanned = registry.UnplannedCommands(CommandSurface.Menu);

        if (unplanned.Count > 0)
            logger.LogWarning(
                "Menu commands with no layout rule ({Count}): {Commands}",
                unplanned.Count, string.Join(", ", unplanned));

        var deadMenuRules = registry.DeadLayoutRules(CommandSurface.Menu);

        if (deadMenuRules.Count > 0)
            logger.LogWarning(
                "Menu layout rules matching no command ({Count}): {Rules}",
                deadMenuRules.Count, string.Join(", ", deadMenuRules));

        var deadContextRules = registry.DeadLayoutRules(CommandSurface.ContextMenu);

        if (deadContextRules.Count > 0)
            logger.LogWarning(
                "Context menu layout rules matching no command ({Count}): {Rules}",
                deadContextRules.Count, string.Join(", ", deadContextRules));

        var deadRibbonRules = registry.DeadLayoutRules(CommandSurface.Ribbon);

        if (deadRibbonRules.Count > 0)
            logger.LogWarning(
                "Ribbon layout rules matching no command ({Count}): {Rules}",
                deadRibbonRules.Count, string.Join(", ", deadRibbonRules));

        var icons = _services!.GetRequiredService<PulseOffice.UI.Icons.IIconCatalog>();

        var withoutIcon = registry.All
            .Where(command => command.Surface.HasFlag(CommandSurface.Ribbon))
            .Where(command => !icons.Contains(command.Id.Value))
            .Select(command => command.Id.Value)
            .Order()
            .ToList();

        if (withoutIcon.Count > 0)
            logger.LogWarning(
                "Ribbon commands without an icon ({Count}): {Commands}",
                withoutIcon.Count, string.Join(", ", withoutIcon));

        var conflicts = registry.ConflictingShortcuts();

        if (conflicts.Count > 0)
            logger.LogWarning(
                "Commands active together that share a shortcut ({Count}): {Conflicts}",
                conflicts.Count, string.Join("; ", conflicts));

        var missingStructure = registry.StructureKeys()
            .Where(key => !texts.Contains(key))
            .ToList();

        if (missingStructure.Count > 0)
            logger.LogWarning(
                "Menu, ribbon or context groups without a translated title ({Count}): {Keys}",
                missingStructure.Count, string.Join(", ", missingStructure));
    }
}
