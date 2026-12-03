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
    ILogger<LinuxLegacyDesktopIntegrationCleanup> logger)
{
    public ILegacyDesktopIntegrationCleanup Select() =>
        host.IsLinux
            ? new LinuxLegacyDesktopIntegrationCleanup(environment, processes, paths.ConfigurationDirectory, logger)
            : new NoLegacyDesktopIntegrationCleanup();
}
