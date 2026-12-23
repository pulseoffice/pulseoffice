using PulseOffice.Platform;
using PulseOffice.Platform.Windows;

namespace PulseOffice.Desktop.Composition;

public sealed class ScannerServiceProvider(IPlatformChoice platform, IExecutableLocator executables, IExternalProcess processes) : IScannerServiceProvider
{
    private IScannerService? _scanner;

    public IScannerService Current => _scanner ??= platform.Pick(Sane, Wia, Sane);

    private IScannerService Wia()
    {
        var wia = new WiaScannerService(processes);
        return wia.IsAvailable ? wia : new UnavailableScannerService("WIA");
    }

    private IScannerService Sane()
    {
        var sane = new SaneScannerService(executables, processes);
        return sane.IsAvailable ? sane : new UnavailableScannerService("scanimage (SANE)");
    }
}
