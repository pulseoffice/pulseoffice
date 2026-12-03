using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Settings;
using PulseOffice.Shell;

namespace PulseOffice.Desktop;

public sealed class ApplicationExit(ServiceProvider services)
{
    private ServiceProvider? _services = services;

    public void Run()
    {
        if (Interlocked.Exchange(ref _services, null) is not { } owned) return;

        try
        {
            foreach (var store in owned.GetServices<ISettingsStore>().OfType<JsonSettingsStore>())
                store.Flush();
            owned.GetService<IDocumentRecovery>()?.DiscardSession();
        }
        finally
        {
            owned.DisposeAsync().AsTask().GetAwaiter().GetResult();
        }
    }
}
