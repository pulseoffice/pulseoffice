using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Platform;
using Xunit;

namespace PulseOffice.Shell.Tests;

public sealed class CupsPrintServiceTests
{
    private sealed class Answers(params (string Command, ProcessOutcome Outcome)[] answers) : IExternalProcess
    {
        public List<(string Executable, IReadOnlyList<string> Arguments, IReadOnlyDictionary<string, string>? Environment)> Calls { get; } = [];

        public Task<ProcessOutcome?> RunAsync(string executable, IReadOnlyList<string> arguments, IReadOnlyDictionary<string, string>? environment = null,
            string? input = null, CancellationToken ct = default)
        {
            Calls.Add((executable, arguments, environment));
            var match = answers.FirstOrDefault(answer => answer.Command == executable + " " + string.Join(' ', arguments));
            return Task.FromResult<ProcessOutcome?>(match.Outcome ?? new ProcessOutcome(0, string.Empty, string.Empty));
        }
    }

    private static CupsPrintService Service(IExternalProcess processes) => new(processes, Settings(processes));

    private static CupsPrinterSettings Settings(IExternalProcess processes) => new(processes, new CupsOptionReader(), NullLogger<CupsPrinterSettings>.Instance);

    [Fact]
    public async Task Printers_come_from_lpstat_with_the_default_marked()
    {
        var processes = new Answers(
            ("lpstat -e", new ProcessOutcome(0, "Office_Laser\nHome\n", string.Empty)),
            ("lpstat -d", new ProcessOutcome(0, "system default destination: Home\n", string.Empty)));

        var printers = await Service(processes).PrintersAsync(TestContext.Current.CancellationToken);

        Assert.Equal([new Printer("Office_Laser", "Office Laser", false), new Printer("Home", "Home", true)], printers);
        Assert.All(processes.Calls, call => Assert.Equal("C", call.Environment!["LC_ALL"]));
    }

    [Fact]
    public async Task A_job_carries_printer_copies_collation_sides_and_an_absolute_path()
    {
        var processes = new Answers();

        var result = await Service(processes).PrintAsync(new PrintRequest
        {
            FilePath = "out.pdf",
            PrinterId = "Home",
            Copies = 2,
            Collate = false,
            Sides = PrintSides.LongEdge,
            Ticket = new PrinterTicket().With("InputSlot", "Tray2").With("ColorModel", "Gray"),
            JobName = "Budget",
        }, TestContext.Current.CancellationToken);

        Assert.True(result.Succeeded);
        var (executable, arguments, _) = Assert.Single(processes.Calls);
        Assert.Equal("lp", executable);
        Assert.Equal(["-d", "Home", "-n", "2", "-o", "collate=false", "-o", "sides=two-sided-long-edge", "-o", "ColorModel=Gray", "-o", "InputSlot=Tray2", "-t", "Budget", Path.GetFullPath("out.pdf")], arguments);
    }

    [Fact]
    public async Task A_refused_job_reports_what_lp_said()
    {
        var processes = new Answers(("lp -o sides=one-sided -t PulseOffice " + Path.GetFullPath("x.pdf"), new ProcessOutcome(1, string.Empty, "lp: The printer or class does not exist.")));

        var result = await Service(processes).PrintAsync(new PrintRequest { FilePath = "x.pdf" }, TestContext.Current.CancellationToken);

        Assert.False(result.Succeeded);
        Assert.Contains("does not exist", result.Diagnostics[0].Message, StringComparison.Ordinal);
    }

    private const string ColorLaser = """
        PageSize/Media Size: *Letter Legal A4
        ColorModel/Color Model: Gray Black *RGB CMYK
        InputSlot/Media Source: *Standard Manual Upper
        StpQuality/Print Quality: None Draft *Standard High
        Resolution/Resolution: *301x300dpi 150dpi 300dpi
        Duplex/2-Sided Printing: None *DuplexNoTumble DuplexTumble
        StpBrightness/Brightness: 0 100 *None 1100 Custom.REAL
        Collate/Collate: *True False
        Single/Only one: *Yes
        """;

    [Fact]
    public async Task Printer_options_come_from_lpoptions_with_features_sides_and_current_choices()
    {
        var processes = new Answers(("lpoptions -p Office -l", new ProcessOutcome(0, ColorLaser, string.Empty)));

        var read = (await Settings(processes).DescribeAsync("Office", TestContext.Current.CancellationToken)).Value!;

        Assert.Equal(PrintSides.LongEdge, read.Sides);
        Assert.Equal(["ColorModel", "InputSlot", "StpQuality", "Resolution", "StpBrightness"], read.Options.Select(option => option.Key));
        Assert.Equal(("RGB", "Color Model"), (read.For(PrinterFeature.Color)!.Current, read.For(PrinterFeature.Color)!.Name));
        Assert.Equal("Standard", read.For(PrinterFeature.Tray)!.Current);
        Assert.Equal("StpQuality", read.For(PrinterFeature.Quality)!.Key);
        Assert.Equal(["0", "100", "None", "1100"], read.Options[^1].Choices.Select(choice => choice.Id));
    }

    [Fact]
    public async Task A_queue_without_a_driver_reports_no_options_and_a_failing_command_its_reason()
    {
        var silent = await Settings(new Answers(("lpoptions -p Raw -l", new ProcessOutcome(0, string.Empty, "lpoptions: Unable to get PPD file for Raw: Not Found"))))
            .DescribeAsync("Raw", TestContext.Current.CancellationToken);
        var failed = await Settings(new Answers(("lpoptions -p Raw -l", new ProcessOutcome(1, string.Empty, "lpoptions: refused"))))
            .DescribeAsync("Raw", TestContext.Current.CancellationToken);

        Assert.True(silent.Value!.IsEmpty);
        Assert.Equal("PRN018", Assert.Single(failed.Diagnostics).Code);
        Assert.Equal(["Raw", "lpoptions: refused"], failed.Diagnostics[0].Arguments);
    }

    [Fact]
    public void Remembered_choices_a_printer_no_longer_offers_are_dropped()
    {
        var description = new CupsOptionReader().Read("ColorModel/Color Model: *Gray RGB\n");

        var admitted = description.Admit(new PrinterTicket { Sides = PrintSides.LongEdge }.With("ColorModel", "RGB").With("InputSlot", "Tray9"));

        Assert.Null(admitted.Sides);
        Assert.Equal("RGB", Assert.Single(admitted.Values).Value);
    }
}
