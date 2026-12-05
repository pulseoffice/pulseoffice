using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;

namespace PulseOffice.Platform;

public interface IPrinterDirectory
{
    IReadOnlyList<Printer> Printers();
}

public sealed class WinspoolPrinterDirectory(ILogger<WinspoolPrinterDirectory> logger) : IPrinterDirectory
{
    private const int LocalPrinters = 0x2;
    private const int ConnectedPrinters = 0x4;
    private const int InfoLevel = 4;
    private const int InsufficientBuffer = 122;

    public IReadOnlyList<Printer> Printers()
    {
        try
        {
            var names = Names();
            var fallback = DefaultName();
            return [.. names.Select(name => new Printer(name, name, string.Equals(name, fallback, StringComparison.OrdinalIgnoreCase)))];
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or Win32Exception or MarshalDirectiveException)
        {
            logger.LogWarning("Printers could not be listed (PRN017): {Reason}: {Message}", ex.GetType().Name, ex.Message);
            return [];
        }
    }

    private List<string> Names()
    {
        EnumPrintersW(LocalPrinters | ConnectedPrinters, null, InfoLevel, IntPtr.Zero, 0, out var needed, out _);
        if (needed <= 0) return [];
        var buffer = Marshal.AllocHGlobal(needed);
        try
        {
            if (!EnumPrintersW(LocalPrinters | ConnectedPrinters, null, InfoLevel, buffer, needed, out _, out var count))
                throw new Win32Exception(Marshal.GetLastPInvokeError());
            var size = Marshal.SizeOf<PrinterInfo4>();
            var names = new List<string>(count);
            for (var index = 0; index < count; index++)
            {
                var info = Marshal.PtrToStructure<PrinterInfo4>(buffer + index * size);
                if (Marshal.PtrToStringUni(info.PrinterName) is { Length: > 0 } name) names.Add(name);
            }

            return names;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    private static string? DefaultName()
    {
        var size = 0;
        if (GetDefaultPrinterW(null, ref size) || Marshal.GetLastPInvokeError() != InsufficientBuffer || size <= 0) return null;
        var buffer = new char[size];
        return GetDefaultPrinterW(buffer, ref size) ? new string(buffer, 0, Math.Max(0, size - 1)) : null;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PrinterInfo4
    {
        public IntPtr PrinterName;
        public IntPtr ServerName;
        public int Attributes;
    }

    [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumPrintersW(int flags, string? name, int level, IntPtr buffer, int size, out int needed, out int returned);

    [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetDefaultPrinterW([Out] char[]? buffer, ref int size);
}
