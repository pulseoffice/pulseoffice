using Microsoft.Extensions.Logging;
using PulseOffice.Platform;
using PulseOffice.Platform.Linux;
using PulseOffice.Settings;

namespace PulseOffice.Desktop.Composition;

public sealed class LegacyDesktopIntegrationCleanupProvider(
    IHostSystem host,
    IEnvironmentVariables environment,
    IExternalProcess processes,
    IUserDataPaths paths,
    ILoggerFactory loggers)
{
    public ILegacyDesktopIntegrationCleanup Select() =>
        host.IsLinux ? Linux() : new NoLegacyDesktopIntegrationCleanup();

    private ILegacyDesktopIntegrationCleanup Linux() =>
        new LinuxLegacyDesktopIntegrationCleanup(environment, processes, paths.ConfigurationDirectory, loggers.CreateLogger<LinuxLegacyDesktopIntegrationCleanup>());
}
