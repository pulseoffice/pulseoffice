using PulseOffice.Platform;

namespace PulseOffice.Desktop.Composition;

public interface IPlatformChoice
{
    T Pick<T>(Func<T> macOS, Func<T> windows, Func<T> linux);
}

public sealed class PlatformChoice(IHostSystem host) : IPlatformChoice
{
    public T Pick<T>(Func<T> macOS, Func<T> windows, Func<T> linux)
    {
        ArgumentNullException.ThrowIfNull(macOS);
        ArgumentNullException.ThrowIfNull(windows);
        ArgumentNullException.ThrowIfNull(linux);
        return host.IsMacOS ? macOS() : host.IsWindows ? windows() : linux();
    }
}
