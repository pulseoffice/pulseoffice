using PulseOffice.Settings;
using PulseOffice.Testing;
using Xunit;

namespace PulseOffice.Desktop.Tests;

public sealed partial class HeadlessDesktopSession : IAsyncLifetime
{
    public async ValueTask InitializeAsync()
    {
        using var dataHome = new TempFolder("pulseoffice-first-start");
        await Session.Dispatch(async () =>
        {
            Environment.SetEnvironmentVariable(UserDataPaths.DataHomeVariable, dataHome.Path);
            try
            {
                await using var suite = await new ExchangeSuiteFactory().Open();
            }
            finally
            {
                TestDataHome.Restore();
            }
        }, CancellationToken.None);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
