using Microsoft.Extensions.Logging;
using PulseOffice.Platform;
using PulseOffice.Platform.Linux;

namespace PulseOffice.Desktop.Composition;

public sealed class SelectionClipboardProvider(IHostSystem host, IEnvironmentVariables environment, ILoggerFactory loggers)
{
    public ISelectionClipboard Select() => host.IsLinux ? Primary() : new NoSelectionClipboard();

    public IClipboardOwner Clipboard() => host.IsLinux ? ClipboardOwner() : new NoClipboardOwner();

    private ISelectionClipboard Primary() =>
        new X11SelectionClipboard(environment, loggers.CreateLogger<X11SelectionClipboard>(), new X11SelectionConnectionFactory());

    private IClipboardOwner ClipboardOwner() =>
        new X11SelectionClipboard(environment, loggers.CreateLogger<X11SelectionClipboard>(), new X11SelectionConnectionFactory(), "CLIPBOARD");
}
