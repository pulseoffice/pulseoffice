using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using PulseOffice.Shell;

namespace PulseOffice.Desktop.Composition;

public sealed class TerminationSignals(IRunMarker marker, ILogger<TerminationSignals> logger) : IDisposable
{
    private readonly List<PosixSignalRegistration> _registrations = [];

    public void Watch()
    {
        if (_registrations.Count > 0) return;
        foreach (var signal in new[] { PosixSignal.SIGTERM, PosixSignal.SIGHUP })
            _registrations.Add(PosixSignalRegistration.Create(signal, Ended));
    }

    public void Dispose()
    {
        foreach (var registration in _registrations) registration.Dispose();
        _registrations.Clear();
    }

    private void Ended(PosixSignalContext context)
    {
        logger.LogInformation("The system asked the app to end ({Signal})", context.Signal);
        marker.End();
    }
}
