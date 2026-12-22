using System.Runtime.InteropServices;

namespace PulseOffice.Platform;

public interface IDialogCentering
{
    IDisposable Over(IntPtr owner);
}

public sealed class Win32DialogCentering : IDialogCentering
{
    private const int CbtHook = 5;
    private const int Activated = 5;
    private const uint NoSize = 0x1;
    private const uint NoZOrder = 0x4;
    private const uint NoActivate = 0x10;
    private const int MonitorNearest = 2;

    public IDisposable Over(IntPtr owner) =>
        OperatingSystem.IsWindows() ? new Placement(owner == IntPtr.Zero ? ProcessForeground() : owner) : Nothing.Instance;

    private static IntPtr ProcessForeground()
    {
        var foreground = GetForegroundWindow();
        if (foreground == IntPtr.Zero) return IntPtr.Zero;
        GetWindowThreadProcessId(foreground, out var process);
        return process == (uint)Environment.ProcessId ? foreground : IntPtr.Zero;
    }

    private sealed class Nothing : IDisposable
    {
        public static readonly Nothing Instance = new();

        public void Dispose()
        {
        }
    }

    private sealed class Placement : IDisposable
    {
        private readonly IntPtr _owner;
        private readonly HookProcedure _procedure;
        private IntPtr _hook;

        public Placement(IntPtr owner)
        {
            _owner = owner;
            _procedure = OnHook;
            if (owner != IntPtr.Zero) _hook = SetWindowsHookExW(CbtHook, _procedure, IntPtr.Zero, GetCurrentThreadId());
        }

        public void Dispose()
        {
            if (_hook == IntPtr.Zero) return;
            UnhookWindowsHookEx(_hook);
            _hook = IntPtr.Zero;
        }

        private IntPtr OnHook(int code, IntPtr window, IntPtr data)
        {
            var next = CallNextHookEx(_hook, code, window, data);
            if (code != Activated || GetAncestor(window, 2) != window) return next;
            if (GetWindowRect(_owner, out var owner) && GetWindowRect(window, out var dialog))
            {
                var width = dialog.Right - dialog.Left;
                var height = dialog.Bottom - dialog.Top;
                var x = owner.Left + (owner.Right - owner.Left - width) / 2;
                var y = owner.Top + (owner.Bottom - owner.Top - height) / 2;
                var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
                if (GetMonitorInfoW(MonitorFromWindow(_owner, MonitorNearest), ref info))
                {
                    x = Math.Clamp(x, info.Work.Left, Math.Max(info.Work.Left, info.Work.Right - width));
                    y = Math.Clamp(y, info.Work.Top, Math.Max(info.Work.Top, info.Work.Bottom - height));
                }

                SetWindowPos(window, IntPtr.Zero, x, y, 0, 0, NoSize | NoZOrder | NoActivate);
            }

            Dispose();
            return next;
        }
    }

    private delegate IntPtr HookProcedure(int code, IntPtr window, IntPtr data);

    [StructLayout(LayoutKind.Sequential)]
    private struct Bounds
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public int Size;
        public Bounds Monitor;
        public Bounds Work;
        public uint Flags;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr SetWindowsHookExW(int kind, HookProcedure procedure, IntPtr module, uint thread);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(IntPtr hook);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr window, IntPtr data);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);

    [DllImport("user32.dll")]
    private static extern IntPtr GetAncestor(IntPtr window, uint flags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(IntPtr window, out Bounds bounds);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr window, int flags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfoW(IntPtr monitor, ref MonitorInfo info);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
}
