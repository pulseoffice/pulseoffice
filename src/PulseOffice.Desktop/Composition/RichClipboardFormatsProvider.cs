using PulseOffice.Platform;
using PulseOffice.Platform.Linux;
using PulseOffice.Platform.MacOS;
using PulseOffice.Platform.Windows;

namespace PulseOffice.Desktop.Composition;

public sealed class RichClipboardFormatsProvider(IPlatformChoice platform) : IRichClipboardFormatsProvider
{
    private readonly Lazy<IRichClipboardFormats> _formats = new(() => platform.Pick<IRichClipboardFormats>(
        () => new MacClipboardFormats(),
        () => new WindowsClipboardFormats(),
        () => new LinuxClipboardFormats()));

    public IRichClipboardFormats Current => _formats.Value;
}
