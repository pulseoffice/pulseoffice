using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Foundation.Diagnostics;
using PulseOffice.Platform;
using Xunit;

namespace PulseOffice.Shell.Tests;

public sealed class WindowsNativePrintTests
{
    private const double A4Width = 595.28;
    private const double A4Height = 841.89;

    private sealed class FixedPrinters(params Printer[] printers) : IPrinterDirectory
    {
        public IReadOnlyList<Printer> Printers() => printers;
    }

    private sealed class Pages : IPrintPageSource
    {
        public int PageCount => 1;
        public PrintPageSize PageSize(int index) => new(A4Width, A4Height);
        public Task<PrintBitmap> RenderAsync(int index, int pixelWidth, int pixelHeight, CancellationToken ct = default) =>
            Task.FromResult(new PrintBitmap(1, 1, [255, 255, 255, 255]));
    }

    private sealed class RecordingSpooler(bool available) : IPrintSpooler
    {
        public List<(string? Printer, string Job, IPrintPageSource Pages, PrinterTicket Ticket)> Jobs { get; } = [];
        public bool IsAvailable => available;

        public Task<OperationResult<bool>> PrintAsync(string? printer, string jobName, IPrintPageSource pages, PrinterTicket ticket, CancellationToken ct = default)
        {
            Jobs.Add((printer, jobName, pages, ticket));
            return Task.FromResult(OperationResult<bool>.Ok(true));
        }
    }

    [Fact]
    public void A_page_is_rasterized_at_most_at_300_dpi_and_stretched_over_the_whole_sheet()
    {
        var raster = new PrintPagePlacement().Place(new PrintPageSize(A4Width, A4Height), new PrinterSurface(600, 600, 100, 120));

        Assert.Equal(new PrintRaster(2480, 3508, -100, -120, 4961, 7016), raster);
    }

    [Fact]
    public void A_low_resolution_printer_gets_a_raster_at_its_own_resolution()
    {
        var raster = new PrintPagePlacement().Place(new PrintPageSize(612, 792), new PrinterSurface(150, 150, 0, 0));

        Assert.Equal(new PrintRaster(1275, 1650, 0, 0, 1275, 1650), raster);
    }

    [Fact]
    public void Standard_papers_are_chosen_by_size_and_landscape_pages_turn_the_paper()
    {
        var papers = new PrintPaperChoice();

        Assert.Equal(new PrintPaper(PrintOrientation.Portrait, 9, 2100, 2970), papers.For(new PrintPageSize(A4Width, A4Height)));
        Assert.Equal(new PrintPaper(PrintOrientation.Landscape, 1, 2159, 2794), papers.For(new PrintPageSize(792, 612)));
        Assert.Equal(new PrintPaper(PrintOrientation.Portrait, 256, 1000, 1500), papers.For(new PrintPageSize(283.46, 425.2)));
    }

    [Fact]
    public async Task Windows_lists_printers_from_the_native_directory_without_a_process()
    {
        var office = new Printer("Office", "Office", true);
        var service = new WindowsPrintService(new FixedPrinters(office), new RecordingSpooler(available: true), new UnavailablePrinterSettings(), NullLogger<WindowsPrintService>.Instance);

        var printers = await service.PrintersAsync(TestContext.Current.CancellationToken);

        Assert.Equal(office, Assert.Single(printers));
    }

    [Fact]
    public async Task Windows_prints_the_rendered_pages_through_the_spooler_without_a_pdf_application()
    {
        var spooler = new RecordingSpooler(available: true);
        var service = new WindowsPrintService(new FixedPrinters(), spooler, new UnavailablePrinterSettings(), NullLogger<WindowsPrintService>.Instance);
        var pages = new Pages();

        var result = await service.PrintAsync(new PrintRequest { FilePath = "unused.pdf", PrinterId = "Office", JobName = "Report", Pages = pages, Sides = PrintSides.ShortEdge },
            TestContext.Current.CancellationToken);

        Assert.True(result.Succeeded);
        var job = Assert.Single(spooler.Jobs);
        Assert.Equal(("Office", "Report", (IPrintPageSource)pages, (PrintSides?)PrintSides.ShortEdge), (job.Printer, job.Job, job.Pages, job.Ticket.Sides));
    }

    [Fact]
    public async Task Without_a_windows_spooler_the_gdi_service_fails_with_a_reason()
    {
        var spooler = new GdiPrintSpooler(new WinspoolPrinterDriver(new Win32DialogCentering(), NullLogger<WinspoolPrinterDriver>.Instance), new Win32DialogCentering(), new DeviceModeTicket(), NullLogger<GdiPrintSpooler>.Instance);
        if (spooler.IsAvailable) return;

        var result = await spooler.PrintAsync("Office", "Report", new Pages(), new PrinterTicket(), TestContext.Current.CancellationToken);

        Assert.Equal("PRN006", Assert.Single(result.Diagnostics).Code);
    }
}
