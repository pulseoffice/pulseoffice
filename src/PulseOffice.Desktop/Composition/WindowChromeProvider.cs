using PulseOffice.Platform;
using PulseOffice.Platform.Linux;
using PulseOffice.Platform.MacOS;
using PulseOffice.Platform.Windows;

namespace PulseOffice.Desktop.Composition;

public sealed class WindowChromeProvider(IPlatformChoice platform) : IWindowChromeProvider
{
    private readonly Lazy<IWindowChrome> _chrome = new(() => platform.Pick<IWindowChrome>(
        () => new MacWindowChrome(),
        () => new WindowsWindowChrome(),
        () => new LinuxWindowChrome()));

    public IWindowChrome Current => _chrome.Value;
}
