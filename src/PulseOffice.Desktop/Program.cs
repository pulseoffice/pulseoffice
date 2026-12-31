using PulseOffice.UI.Theming;
using Avalonia;
using Microsoft.Extensions.Logging;
using PulseOffice.Diagnostics;
using PulseOffice.Platform;
using Serilog;
using Serilog.Events;

namespace PulseOffice.Desktop;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        var startedAt = System.Diagnostics.Stopwatch.GetTimestamp();
        var debugBuild = typeof(Program).Assembly
            .GetCustomAttributes(typeof(System.Reflection.AssemblyConfigurationAttribute), false)
            .OfType<System.Reflection.AssemblyConfigurationAttribute>()
            .Any(attribute => attribute.Configuration == "Debug");
        var levelSwitch = new Serilog.Core.LoggingLevelSwitch();
        var logDetail = new SwitchedLogDetail(levelSwitch, debugBuild ? LogEventLevel.Debug : LogEventLevel.Fatal);
        logDetail.Apply(new Startup.SettingsFileText(new PulseOffice.Settings.UserDataPaths().SettingsFile).Read(PulseOffice.Shell.ShellSettingKeys.LogLevel));
        var loggerFactory = LogConfiguration.Initialize(new LogOptions { LevelSwitch = levelSwitch, WriteToConsole = debugBuild });
        LogConfiguration.CaptureUnhandledExceptions();

        try
        {
            Log.Information("Starting PulseOffice; logging ready {Elapsed} ms after Main", Since(startedAt));
            using var instances = new InstanceHandOff(new LocalSocketInstanceTransport(
                Path.Combine(new PulseOffice.Settings.UserDataPaths().ConfigurationDirectory, "instance.sock"),
                new PrivateFilesFactory().Create(),
                loggerFactory.CreateLogger<InstanceHandOff>()), loggerFactory.CreateLogger<InstanceHandOff>());
            if (instances.TryForward(args)) return;
            var arrivals = instances.Listen();
            Log.Information("Instance hand-off checked {Elapsed} ms after Main", Since(startedAt));
            if (!DisplayIsReady()) return;
            var fontFallbacks = new PulseOffice.UI.Controls.Fonts.InterfaceFontFallbacks();
            var launch = Launch(loggerFactory, fontFallbacks, startedAt);
            BuildAvaloniaApp(loggerFactory, logDetail, new PulseOffice.UI.Controls.Fonts.FontFamilyMappingTable(new PulseOffice.UI.Controls.Fonts.RegularFaceFirst()), fontFallbacks, arrivals, launch)
                .AfterSetup(_ => Log.Information("Avalonia set up {Elapsed} ms after Main", Since(startedAt)))
                .StartWithClassicDesktopLifetime(args);
        }
        catch (Exception ex)
        {
            LogConfiguration.WriteCrash(ex, "Program.Main", terminating: true);
            throw;
        }
        finally
        {
            Log.Information("Shutting down PulseOffice");
            LogConfiguration.Shutdown();
        }
    }

    private static double Since(long startedAt) => System.Diagnostics.Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds;

    private static Startup.IStartupLaunch Launch(ILoggerFactory loggerFactory, PulseOffice.UI.Controls.Fonts.InterfaceFontFallbacks fontFallbacks, long startedAt)
    {
        var logger = loggerFactory.CreateLogger("PulseOffice.Startup");
        if (!new Startup.SplashPolicy(Environment.GetEnvironmentVariable(Startup.SplashPolicy.Variable)).Shows)
            return new Startup.ImmediateStartupLaunch(logger, startedAt);
        return new Startup.SplashStartupLaunch(
            new Startup.SettingsFileStartupPreferences(
                new PulseOffice.Settings.UserDataPaths().SettingsFile, PulseOffice.Shell.ShellSettingKeys.Theme, PulseOffice.Shell.ShellSettingKeys.Language),
            new PulseOffice.UI.Controls.Fonts.HeadingFaceFallbacks(fontFallbacks),
            new PulseOffice.Updates.EntryAssemblyVersion(),
            new Startup.MeasuredStartupStepWeights(),
            logger,
            startedAt);
    }

    private static IActiveDisplayProbe MacProbe() => new PulseOffice.Platform.MacOS.MacActiveDisplayProbe();

    private static bool DisplayIsReady()
    {
        IHostSystem host = new RuntimeHostSystem();
        IActiveDisplayProbe probe = host.IsMacOS ? MacProbe() : new AlwaysActiveDisplayProbe();
        var gate = new DisplayReadinessGate(probe, new SystemDisplayWaitClock());
        if (!probe.HasActiveDisplay()) Log.Warning("No active display (screen off or locked); waiting for one before starting the UI");
        var outcome = gate.WaitForActiveDisplay(DisplayWaitTimeout);
        if (outcome == DisplayReadinessOutcome.ReadyAfterWaiting) Log.Information("Active display available, starting the UI");
        if (outcome != DisplayReadinessOutcome.TimedOut) return true;
        Log.Error("No active display after {Timeout}; PulseOffice cannot start its renderer and exits", DisplayWaitTimeout);
        Environment.ExitCode = 2;
        return false;
    }

    private static readonly TimeSpan DisplayWaitTimeout = TimeSpan.FromMinutes(10);

    public static AppBuilder BuildAvaloniaApp() => BuildAvaloniaApp(
        null, null, new PulseOffice.UI.Controls.Fonts.FontFamilyMappingTable(), new PulseOffice.UI.Controls.Fonts.InterfaceFontFallbacks(), null,
        new Startup.ImmediateStartupLaunch(Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance, System.Diagnostics.Stopwatch.GetTimestamp()));

    private static AppBuilder BuildAvaloniaApp(
        Microsoft.Extensions.Logging.ILoggerFactory? loggerFactory, ILogDetail? logDetail, PulseOffice.UI.Controls.Fonts.FontFamilyMappingTable fontMappings,
        PulseOffice.UI.Controls.Fonts.InterfaceFontFallbacks fontFallbacks,
        IInstanceArrivalSink? instanceArrivals, Startup.IStartupLaunch launch)
    {
        fontMappings.Bundle(BundledFontFamily, new Avalonia.Media.FontFamily(BundledFontCollection + "#" + BundledFontFamily));
        return AppBuilder.Configure(() => new App { LoggerFactory = loggerFactory, LogDetail = logDetail, FontMappings = fontMappings, FontFallbacks = fontFallbacks, InstanceArrivals = instanceArrivals, Launch = launch })
            .UsePlatformDetect()
            .WithInterFont().WithDirectedText()
            .With(new Avalonia.Media.FontManagerOptions { FontFamilyMappings = fontMappings, FontFallbacks = fontFallbacks })
            .With(new MacOSPlatformOptions { DisableDefaultApplicationMenuItems = true })
            .With(new X11PlatformOptions { EnableDrawnDecorations = true })
            .AfterSetup(builder => new DeveloperTools.ConfiguredDeveloperTools().Attach(builder.Instance!))
            .LogToTrace();
    }

    private const string BundledFontFamily = "Inter";

    private const string BundledFontCollection = "fonts:Inter";
}
