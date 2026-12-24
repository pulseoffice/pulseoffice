using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Settings;
using PulseOffice.Shell;

namespace PulseOffice.Desktop;

public sealed class ApplicationExit(ServiceProvider services)
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(5);

    private ServiceProvider? _services = services;

    public void Run()
    {
        if (Interlocked.Exchange(ref _services, null) is not { } owned) return;

        try
        {
            owned.GetService<IDocumentLocks>()?.ReleaseAll();
            foreach (var store in owned.GetServices<ISettingsStore>().OfType<JsonSettingsStore>())
                store.Flush();
            owned.GetService<IDocumentRecovery>()?.DiscardSession();
            owned.GetService<IRunMarker>()?.End();
        }
        finally
        {
            var disposal = owned.DisposeAsync().AsTask();
            var patience = System.Diagnostics.Stopwatch.StartNew();
            while (!disposal.IsCompleted && patience.Elapsed < Patience) Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            if (disposal.IsCompleted) disposal.GetAwaiter().GetResult();
        }
    }
}
