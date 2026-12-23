using PulseOffice.Platform;
using PulseOffice.Platform.Linux;
using PulseOffice.Platform.MacOS;
using PulseOffice.Platform.Windows;

namespace PulseOffice.Desktop.Composition;

public sealed class UpdateInstallerProvider(IPlatformChoice platform, IHostSystem host, IExternalProcess processes, IAppImageLocation appImage)
{
    public IUpdateInstaller Select() => platform.Pick<IUpdateInstaller>(
        () => new MacUpdateInstaller(processes),
        () => new WindowsUpdateInstaller(),
        () => host.IsLinux ? new AppImageUpdateInstaller(appImage) : new ManualUpdateInstaller());
}
