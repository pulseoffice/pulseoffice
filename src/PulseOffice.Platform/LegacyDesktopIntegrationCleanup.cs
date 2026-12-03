namespace PulseOffice.Platform;

public interface ILegacyDesktopIntegrationCleanup
{
    Task RunOnceAsync(CancellationToken ct = default);
}

public sealed class NoLegacyDesktopIntegrationCleanup : ILegacyDesktopIntegrationCleanup
{
    public Task RunOnceAsync(CancellationToken ct = default) => Task.CompletedTask;
}
