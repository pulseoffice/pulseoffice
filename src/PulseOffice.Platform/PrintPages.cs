namespace PulseOffice.Platform;

public readonly record struct PrintPageSize(double WidthPoints, double HeightPoints)
{
    public bool IsLandscape => WidthPoints > HeightPoints;
}

public sealed record PrintBitmap(int Width, int Height, byte[] Bgra);

public interface IPrintPageSource
{
    int PageCount { get; }

    PrintPageSize PageSize(int index);

    Task<PrintBitmap> RenderAsync(int index, int pixelWidth, int pixelHeight, CancellationToken ct = default);
}

public sealed record PrinterSurface(int DpiX, int DpiY, int OffsetX, int OffsetY);

public sealed record PrintRaster(int PixelWidth, int PixelHeight, int DeviceX, int DeviceY, int DeviceWidth, int DeviceHeight);

public enum PrintOrientation
{
    Portrait = 1,
    Landscape = 2,
}

public sealed record PrintPaper(PrintOrientation Orientation, short PaperSize, short WidthTenthsOfMillimetre, short LengthTenthsOfMillimetre);

public sealed class PrintPagePlacement
{
    public const int MaximumRasterDpi = 300;
    private const double PointsPerInch = 72;

    public PrintRaster Place(PrintPageSize page, PrinterSurface surface)
    {
        ArgumentNullException.ThrowIfNull(surface);
        var dpiX = Math.Max(1, surface.DpiX);
        var dpiY = Math.Max(1, surface.DpiY);
        var rasterX = Math.Min(dpiX, MaximumRasterDpi);
        var rasterY = Math.Min(dpiY, MaximumRasterDpi);
        return new PrintRaster(
            Pixels(page.WidthPoints, rasterX),
            Pixels(page.HeightPoints, rasterY),
            -surface.OffsetX,
            -surface.OffsetY,
            Pixels(page.WidthPoints, dpiX),
            Pixels(page.HeightPoints, dpiY));
    }

    private static int Pixels(double points, int dpi) => Math.Max(1, (int)Math.Round(points / PointsPerInch * dpi, MidpointRounding.AwayFromZero));
}

public sealed class PrintPaperChoice
{
    private const short UserDefined = 256;
    private const double TenthsOfMillimetrePerPoint = 254.0 / 72.0;
    private const int Tolerance = 20;

    private static readonly (short Code, int Width, int Length)[] Standard =
    [
        (9, 2100, 2970),
        (1, 2159, 2794),
        (5, 2159, 3556),
        (8, 2970, 4200),
        (11, 1480, 2100),
        (13, 1820, 2570),
        (7, 1841, 2667),
    ];

    public PrintPaper For(PrintPageSize page)
    {
        var shortEdge = Tenths(Math.Min(page.WidthPoints, page.HeightPoints));
        var longEdge = Tenths(Math.Max(page.WidthPoints, page.HeightPoints));
        var orientation = page.IsLandscape ? PrintOrientation.Landscape : PrintOrientation.Portrait;
        foreach (var (code, width, length) in Standard)
            if (Math.Abs(width - shortEdge) <= Tolerance && Math.Abs(length - longEdge) <= Tolerance)
                return new PrintPaper(orientation, code, (short)width, (short)length);
        return new PrintPaper(orientation, UserDefined, (short)shortEdge, (short)longEdge);
    }

    private static int Tenths(double points) => (int)Math.Clamp(Math.Round(points * TenthsOfMillimetrePerPoint), 1, short.MaxValue);
}

public interface IPrintSpooler
{
    bool IsAvailable { get; }

    Task<PulseOffice.Foundation.Diagnostics.OperationResult<bool>> PrintAsync(string? printer, string jobName, IPrintPageSource pages, PrinterTicket ticket, CancellationToken ct = default);
}
