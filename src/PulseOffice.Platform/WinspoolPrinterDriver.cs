using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using PulseOffice.Foundation.Diagnostics;

namespace PulseOffice.Platform;

public sealed class WinspoolPrinterDriver(IDialogCentering centering, ILogger<WinspoolPrinterDriver> logger) : IPrinterDriver
{
    private const int OutBuffer = 2;
    private const int InPrompt = 4;
    private const int InBuffer = 8;
    private const int Accepted = 1;
    private const int PortLevel = 5;
    private const ushort BinsCapability = 6;
    private const ushort DuplexCapability = 7;
    private const ushort BinNamesCapability = 12;
    private const ushort ResolutionsCapability = 13;
    private const ushort ColorCapability = 32;
    private const int BinNameLength = 24;

    public bool IsAvailable => OperatingSystem.IsWindows();

    public OperationResult<DeviceMode> Mode(string printer) => Answered(Properties(printer, null, IntPtr.Zero, OutBuffer));

    public OperationResult<DeviceMode> Merge(string printer, DeviceMode mode)
    {
        ArgumentNullException.ThrowIfNull(mode);
        return Answered(Properties(printer, mode, IntPtr.Zero, InBuffer | OutBuffer));
    }

    public Task<OperationResult<DeviceMode?>> EditAsync(string printer, DeviceMode mode, IntPtr owner)
    {
        ArgumentNullException.ThrowIfNull(mode);
        var completion = new TaskCompletionSource<OperationResult<DeviceMode?>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                using var placed = centering.Over(owner);
                completion.SetResult(Properties(printer, mode, owner, InBuffer | InPrompt | OutBuffer));
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                completion.SetResult(OperationResult<DeviceMode?>.Fail(Diagnostic.Error("PRN021", $"{ex.GetType().Name}: {ex.Message}")));
            }
        }) { IsBackground = true, Name = "Printer properties" };
        if (OperatingSystem.IsWindows()) thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task;
    }

    public PrinterDeviceFacts Facts(string printer)
    {
        if (!IsAvailable) return new PrinterDeviceFacts(false, false, [], []);
        try
        {
            var port = Port(printer);
            return new PrinterDeviceFacts(
                DeviceCapabilitiesW(printer, port, DuplexCapability, IntPtr.Zero, IntPtr.Zero) == 1,
                DeviceCapabilitiesW(printer, port, ColorCapability, IntPtr.Zero, IntPtr.Zero) == 1,
                Bins(printer, port),
                Resolutions(printer, port));
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or MarshalDirectiveException)
        {
            logger.LogWarning("The capabilities of printer {Printer} could not be read (PRN020): {Reason}: {Message}", printer, ex.GetType().Name, ex.Message);
            return new PrinterDeviceFacts(false, false, [], []);
        }
    }

    private OperationResult<DeviceMode?> Properties(string printer, DeviceMode? input, IntPtr owner, int mode)
    {
        if (!IsAvailable) return Refused("printer drivers are only available on Windows");
        if (!OpenPrinterW(printer, out var handle, IntPtr.Zero)) return Refused(LastError());
        var output = IntPtr.Zero;
        var given = IntPtr.Zero;
        try
        {
            var size = DocumentPropertiesW(IntPtr.Zero, handle, printer, IntPtr.Zero, IntPtr.Zero, 0);
            if (size < DeviceMode.LeastLength) return Refused(LastError());
            output = Marshal.AllocHGlobal(size);
            if (input is not null)
            {
                given = Marshal.AllocHGlobal(input.Bytes.Length);
                Marshal.Copy(input.Bytes.ToArray(), 0, given, input.Bytes.Length);
            }

            var answer = DocumentPropertiesW(owner, handle, printer, output, given, mode);
            if (answer < 0) return Refused(LastError());
            if (answer != Accepted) return OperationResult<DeviceMode?>.Ok(null);
            var bytes = new byte[size];
            Marshal.Copy(output, bytes, 0, size);
            return DeviceMode.From(bytes) is { } read
                ? OperationResult<DeviceMode?>.Ok(read)
                : Refused("the driver returned incomplete settings");
        }
        finally
        {
            Marshal.FreeHGlobal(output);
            Marshal.FreeHGlobal(given);
            ClosePrinter(handle);
        }
    }

    private static OperationResult<DeviceMode> Answered(OperationResult<DeviceMode?> properties) => properties switch
    {
        { Succeeded: true, Value: { } mode } => OperationResult<DeviceMode>.Ok(mode),
        { Succeeded: true } => OperationResult<DeviceMode>.Fail([.. Refused("the driver returned no settings").Diagnostics]),
        _ => OperationResult<DeviceMode>.Fail([.. properties.Diagnostics]),
    };

    private static OperationResult<DeviceMode?> Refused(string reason) => OperationResult<DeviceMode?>.Fail(Diagnostic.Error("PRN009", reason).With(reason));

    private List<PrinterBin> Bins(string printer, string? port)
    {
        var numbers = Capability(printer, port, BinsCapability, sizeof(short));
        var names = Capability(printer, port, BinNamesCapability, BinNameLength * sizeof(char));
        var count = Math.Min(numbers.Length / sizeof(short), names.Length / (BinNameLength * sizeof(char)));
        var bins = new List<PrinterBin>(count);
        for (var index = 0; index < count; index++)
        {
            var name = System.Text.Encoding.Unicode.GetString(names, index * BinNameLength * sizeof(char), BinNameLength * sizeof(char));
            var end = name.IndexOf('\0', StringComparison.Ordinal);
            if ((end < 0 ? name : name[..end]).Trim() is { Length: > 0 } shown) bins.Add(new PrinterBin(BitConverter.ToInt16(numbers, index * sizeof(short)), shown));
        }

        return bins;
    }

    private List<PrinterResolution> Resolutions(string printer, string? port)
    {
        var pairs = Capability(printer, port, ResolutionsCapability, 2 * sizeof(int));
        var resolutions = new List<PrinterResolution>();
        for (var offset = 0; offset + 2 * sizeof(int) <= pairs.Length; offset += 2 * sizeof(int))
            resolutions.Add(new PrinterResolution(BitConverter.ToInt32(pairs, offset), BitConverter.ToInt32(pairs, offset + sizeof(int))));
        return resolutions;
    }

    private static byte[] Capability(string printer, string? port, ushort capability, int itemSize)
    {
        var count = DeviceCapabilitiesW(printer, port, capability, IntPtr.Zero, IntPtr.Zero);
        if (count <= 0) return [];
        var buffer = Marshal.AllocHGlobal(count * itemSize);
        try
        {
            var written = Math.Min(count, DeviceCapabilitiesW(printer, port, capability, buffer, IntPtr.Zero));
            if (written <= 0) return [];
            var bytes = new byte[written * itemSize];
            Marshal.Copy(buffer, bytes, 0, bytes.Length);
            return bytes;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    private static string? Port(string printer)
    {
        if (!OpenPrinterW(printer, out var handle, IntPtr.Zero)) return null;
        var buffer = IntPtr.Zero;
        try
        {
            GetPrinterW(handle, PortLevel, IntPtr.Zero, 0, out var needed);
            if (needed <= 0) return null;
            buffer = Marshal.AllocHGlobal(needed);
            return GetPrinterW(handle, PortLevel, buffer, needed, out _) ? Marshal.PtrToStringUni(Marshal.ReadIntPtr(buffer, IntPtr.Size)) : null;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
            ClosePrinter(handle);
        }
    }

    private static string LastError() => new Win32Exception(Marshal.GetLastPInvokeError()).Message;

    [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool OpenPrinterW(string printer, out IntPtr handle, IntPtr defaults);

    [DllImport("winspool.drv", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ClosePrinter(IntPtr handle);

    [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetPrinterW(IntPtr printer, int level, IntPtr buffer, int size, out int needed);

    [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int DocumentPropertiesW(IntPtr window, IntPtr printer, string device, IntPtr output, IntPtr input, int mode);

    [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int DeviceCapabilitiesW(string printer, string? port, ushort capability, IntPtr output, IntPtr mode);
}
