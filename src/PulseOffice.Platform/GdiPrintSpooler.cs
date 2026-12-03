using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using PulseOffice.Foundation.Diagnostics;

namespace PulseOffice.Platform;

public sealed class GdiPrintSpooler(ILogger<GdiPrintSpooler> logger) : IPrintSpooler
{
    private const int LogPixelsX = 88;
    private const int LogPixelsY = 90;
    private const int PhysicalOffsetX = 112;
    private const int PhysicalOffsetY = 113;
    private const int HalfTone = 4;
    private const uint SourceCopy = 0x00CC0020;
    private const int OutBuffer = 2;
    private const uint FieldOrientation = 0x1;
    private const uint FieldPaperSize = 0x2;
    private const uint FieldPaperLength = 0x4;
    private const uint FieldPaperWidth = 0x8;
    private const int FieldsOffset = 72;
    private const int OrientationOffset = 76;
    private const int PaperSizeOffset = 78;
    private const int PaperLengthOffset = 80;
    private const int PaperWidthOffset = 82;

    private readonly PrintPagePlacement _placement = new();
    private readonly PrintPaperChoice _papers = new();

    public bool IsAvailable => OperatingSystem.IsWindows();

    public Task<OperationResult<bool>> PrintAsync(string? printer, string jobName, IPrintPageSource pages, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(pages);
        if (!IsAvailable) return Task.FromResult(Failure("PRN006", "GDI printing is only available on Windows"));
        if (pages.PageCount == 0) return Task.FromResult(Failure("PRN007", "nothing to print"));
        return Task.Run(() => SpoolAsync(printer, jobName, pages, ct), ct);
    }

    private async Task<OperationResult<bool>> SpoolAsync(string? printer, string jobName, IPrintPageSource pages, CancellationToken ct)
    {
        var name = string.IsNullOrEmpty(printer) ? DefaultPrinter() : printer;
        if (string.IsNullOrEmpty(name)) return Failure("PRN008", "no printer is selected and Windows has no default printer");

        var mode = DeviceMode(name);
        if (mode == IntPtr.Zero) return Failure("PRN009", $"the settings of printer '{name}' could not be read: {LastError()}");

        var dc = IntPtr.Zero;
        var started = false;
        try
        {
            var paper = _papers.For(pages.PageSize(0));
            Apply(mode, paper);
            dc = CreateDCW("WINSPOOL", name, null, mode);
            if (dc == IntPtr.Zero) return Failure("PRN010", $"printer '{name}' could not be opened: {LastError()}");

            var info = new DocumentInfo { Size = Marshal.SizeOf<DocumentInfo>(), DocumentName = jobName };
            if (StartDocW(dc, ref info) <= 0) return Failure("PRN011", $"the print job could not start on '{name}': {LastError()}");
            started = true;

            for (var index = 0; index < pages.PageCount; index++)
            {
                ct.ThrowIfCancellationRequested();
                var size = pages.PageSize(index);
                var wanted = _papers.For(size);
                if (wanted != paper)
                {
                    paper = wanted;
                    Apply(mode, paper);
                    if (ResetDCW(dc, mode) == IntPtr.Zero) logger.LogWarning("Printer {Printer} kept its paper for page {Page}: {Reason}", name, index + 1, LastError());
                }

                var raster = _placement.Place(size, Surface(dc));
                var bitmap = await pages.RenderAsync(index, raster.PixelWidth, raster.PixelHeight, ct).ConfigureAwait(false);
                if (StartPage(dc) <= 0) return Abort(dc, ref started, "PRN012", $"page {index + 1} could not start: {LastError()}");
                if (!Draw(dc, raster, bitmap)) return Abort(dc, ref started, "PRN013", $"page {index + 1} could not be drawn: {LastError()}");
                if (EndPage(dc) <= 0) return Abort(dc, ref started, "PRN014", $"page {index + 1} could not be sent: {LastError()}");
            }

            started = false;
            if (EndDoc(dc) <= 0) return Failure("PRN015", $"the print job could not be closed on '{name}': {LastError()}");
            logger.LogInformation("Printed {Pages} pages on {Printer}", pages.PageCount, name);
            return OperationResult<bool>.Ok(true);
        }
        catch (OperationCanceledException)
        {
            if (started) AbortDoc(dc);
            started = false;
            throw;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            if (started) AbortDoc(dc);
            started = false;
            return Failure("PRN016", $"{ex.GetType().Name}: {ex.Message}");
        }
        finally
        {
            if (dc != IntPtr.Zero) DeleteDC(dc);
            Marshal.FreeHGlobal(mode);
        }
    }

    private OperationResult<bool> Abort(IntPtr dc, ref bool started, string code, string reason)
    {
        AbortDoc(dc);
        started = false;
        return Failure(code, reason);
    }

    private OperationResult<bool> Failure(string code, string reason)
    {
        logger.LogWarning("Printing failed ({Code}): {Reason}", code, reason);
        return OperationResult<bool>.Fail(Diagnostic.Error(code, reason).With(reason));
    }

    private static string LastError() => new Win32Exception(Marshal.GetLastPInvokeError()).Message;

    private static PrinterSurface Surface(IntPtr dc) => new(
        GetDeviceCaps(dc, LogPixelsX), GetDeviceCaps(dc, LogPixelsY),
        GetDeviceCaps(dc, PhysicalOffsetX), GetDeviceCaps(dc, PhysicalOffsetY));

    private static bool Draw(IntPtr dc, PrintRaster raster, PrintBitmap bitmap)
    {
        if (bitmap.Width <= 0 || bitmap.Height <= 0 || bitmap.Bgra.Length < bitmap.Width * bitmap.Height * 4) return false;
        SetStretchBltMode(dc, HalfTone);
        SetBrushOrgEx(dc, 0, 0, IntPtr.Zero);
        var header = new BitmapInfoHeader
        {
            Size = Marshal.SizeOf<BitmapInfoHeader>(),
            Width = bitmap.Width,
            Height = -bitmap.Height,
            Planes = 1,
            BitCount = 32,
        };
        var lines = StretchDIBits(dc, raster.DeviceX, raster.DeviceY, raster.DeviceWidth, raster.DeviceHeight,
            0, 0, bitmap.Width, bitmap.Height, bitmap.Bgra, ref header, 0, SourceCopy);
        return lines > 0;
    }

    private static string? DefaultPrinter()
    {
        var length = 0;
        GetDefaultPrinterW(null, ref length);
        if (length <= 0) return null;
        var name = new char[length];
        return GetDefaultPrinterW(name, ref length) ? new string(name, 0, Math.Max(0, length - 1)) : null;
    }

    private static IntPtr DeviceMode(string printer)
    {
        if (!OpenPrinterW(printer, out var handle, IntPtr.Zero)) return IntPtr.Zero;
        try
        {
            var size = DocumentPropertiesW(IntPtr.Zero, handle, printer, IntPtr.Zero, IntPtr.Zero, 0);
            if (size <= 0) return IntPtr.Zero;
            var mode = Marshal.AllocHGlobal(size);
            if (DocumentPropertiesW(IntPtr.Zero, handle, printer, mode, IntPtr.Zero, OutBuffer) >= 0) return mode;
            Marshal.FreeHGlobal(mode);
            return IntPtr.Zero;
        }
        finally
        {
            ClosePrinter(handle);
        }
    }

    private static void Apply(IntPtr mode, PrintPaper paper)
    {
        var fields = (uint)Marshal.ReadInt32(mode, FieldsOffset);
        Marshal.WriteInt32(mode, FieldsOffset, (int)(fields | FieldOrientation | FieldPaperSize | FieldPaperLength | FieldPaperWidth));
        Marshal.WriteInt16(mode, OrientationOffset, (short)paper.Orientation);
        Marshal.WriteInt16(mode, PaperSizeOffset, paper.PaperSize);
        Marshal.WriteInt16(mode, PaperLengthOffset, paper.LengthTenthsOfMillimetre);
        Marshal.WriteInt16(mode, PaperWidthOffset, paper.WidthTenthsOfMillimetre);
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DocumentInfo
    {
        public int Size;
        public string DocumentName;
        public string? Output;
        public string? DataType;
        public int Type;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfoHeader
    {
        public int Size;
        public int Width;
        public int Height;
        public short Planes;
        public short BitCount;
        public int Compression;
        public int SizeImage;
        public int XPelsPerMeter;
        public int YPelsPerMeter;
        public int ClrUsed;
        public int ClrImportant;
    }

    [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetDefaultPrinterW([Out] char[]? buffer, ref int size);

    [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool OpenPrinterW(string printer, out IntPtr handle, IntPtr defaults);

    [DllImport("winspool.drv", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ClosePrinter(IntPtr handle);

    [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int DocumentPropertiesW(IntPtr window, IntPtr printer, string device, IntPtr output, IntPtr input, int mode);

    [DllImport("gdi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateDCW(string driver, string device, string? output, IntPtr mode);

    [DllImport("gdi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr ResetDCW(IntPtr dc, IntPtr mode);

    [DllImport("gdi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeleteDC(IntPtr dc);

    [DllImport("gdi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int StartDocW(IntPtr dc, ref DocumentInfo info);

    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern int StartPage(IntPtr dc);

    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern int EndPage(IntPtr dc);

    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern int EndDoc(IntPtr dc);

    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern int AbortDoc(IntPtr dc);

    [DllImport("gdi32.dll")]
    private static extern int GetDeviceCaps(IntPtr dc, int index);

    [DllImport("gdi32.dll")]
    private static extern int SetStretchBltMode(IntPtr dc, int mode);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetBrushOrgEx(IntPtr dc, int x, int y, IntPtr previous);

    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern int StretchDIBits(IntPtr dc, int destX, int destY, int destWidth, int destHeight,
        int sourceX, int sourceY, int sourceWidth, int sourceHeight, byte[] bits, ref BitmapInfoHeader info, uint usage, uint operation);
}
