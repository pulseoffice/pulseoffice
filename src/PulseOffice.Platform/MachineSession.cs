using System.Globalization;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;

namespace PulseOffice.Platform;

public interface IMachineSession
{
    string? Identifier { get; }
}

public sealed class MachineSession(IHostSystem host) : IMachineSession
{
    private const string LinuxBootIdentifier = "/proc/sys/kernel/random/boot_id";
    private const string MacBootIdentifier = "kern.bootsessionuuid";
    private const string WindowsBootKey = @"SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management\PrefetchParameters";
    private const string WindowsBootValue = "BootId";
    private const uint NumbersOnly = 0x10;

    private static readonly IntPtr LocalMachine = unchecked((IntPtr)(int)0x80000002);

    public string? Identifier
    {
        get
        {
            try
            {
                if (host.IsLinux) return Meaningful(File.ReadAllText(LinuxBootIdentifier));
                if (host.IsMacOS) return Meaningful(ReadMac());
                return host.IsWindows ? ReadWindows() : null;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or DllNotFoundException or EntryPointNotFoundException)
            {
                return null;
            }
        }
    }

    private static string? Meaningful(string? text) => text?.Trim('\0', ' ', '\r', '\n') is { Length: > 0 } trimmed ? trimmed : null;

    [SupportedOSPlatform("macos")]
    private static string? ReadMac()
    {
        var buffer = new byte[128];
        var length = (nuint)buffer.Length;
        return sysctlbyname(MacBootIdentifier, buffer, ref length, IntPtr.Zero, 0) == 0 ? Encoding.ASCII.GetString(buffer, 0, (int)length) : null;
    }

    [SupportedOSPlatform("windows")]
    private static string? ReadWindows()
    {
        var size = (uint)sizeof(uint);
        return RegGetValueW(LocalMachine, WindowsBootKey, WindowsBootValue, NumbersOnly, IntPtr.Zero, out var number, ref size) == 0
            ? number.ToString(CultureInfo.InvariantCulture)
            : null;
    }

    [DllImport("libSystem.dylib")]
    private static extern int sysctlbyname([MarshalAs(UnmanagedType.LPUTF8Str)] string name, byte[] value, ref nuint length, IntPtr newValue, nuint newLength);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
    private static extern int RegGetValueW(IntPtr key, string subKey, string value, uint flags, IntPtr type, out uint data, ref uint size);
}
