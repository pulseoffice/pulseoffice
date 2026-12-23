using PulseOffice.Platform;
using PulseOffice.Platform.Linux;
using PulseOffice.Platform.MacOS;
using PulseOffice.Platform.Windows;

namespace PulseOffice.Desktop.Composition;

public sealed class MailComposerProvider(IPlatformChoice platform, IExecutableLocator executables, IExternalProcess processes) : IMailComposerProvider
{
    private IMailComposer? _composer;

    public IMailComposer Current => _composer ??= platform.Pick(
        () => Available(new MailAppComposer(executables, processes)),
        Mapi,
        () => Available(new XdgMailComposer(executables, processes)));

    private static IMailComposer Mapi()
    {
        var mapi = new MapiMailComposer();
        return mapi.IsAvailable ? mapi : new ShellMailComposer();
    }

    private static IMailComposer Available(IMailComposer composer) => composer.IsAvailable ? composer : new UnavailableMailComposer();
}

public sealed class FileSharingProvider(IPlatformChoice platform, ISharingProcessRunner processes, IExecutableLocator executables) : IFileSharingProvider
{
    private IFileSharing? _sharing;

    public IFileSharing Current => _sharing ??= Available(platform.Pick<IFileSharing>(
        () => new BluetoothExchangeSharing(processes),
        () => new FsquirtSharing(processes),
        () => new BluetoothSendToSharing(processes, executables)));

    private static IFileSharing Available(IFileSharing sharing) => sharing.IsAvailable ? sharing : new UnavailableFileSharing();
}
