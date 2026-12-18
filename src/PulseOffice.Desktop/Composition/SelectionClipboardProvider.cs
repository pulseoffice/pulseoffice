using Microsoft.Extensions.Logging;
using PulseOffice.Platform;
using PulseOffice.Platform.Linux;

namespace PulseOffice.Desktop.Composition;

public sealed class SelectionClipboardProvider(IHostSystem host, IEnvironmentVariables environment, ILogger<X11SelectionClipboard> logger)
{
    public ISelectionClipboard Select() =>
        host.IsLinux ? new X11SelectionClipboard(environment, logger) : new NoSelectionClipboard();

    public IClipboardOwner Clipboard() =>
        host.IsLinux ? new X11SelectionClipboard(environment, logger, "CLIPBOARD") : new NoClipboardOwner();
}
