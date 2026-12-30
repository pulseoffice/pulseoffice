using System.Buffers.Binary;
using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Foundation.Diagnostics;
using PulseOffice.Platform;
using Xunit;

namespace PulseOffice.Shell.Tests;

public sealed class WindowsPrinterSettingsTests
{
    private const int PrivateLength = 8;
    private const int Length = 220 + PrivateLength;

    private static readonly PrinterDeviceFacts Facts = new(true, true, [new PrinterBin(15, "Automatic"), new PrinterBin(260, "Tray 2")], [new PrinterResolution(600, 600), new PrinterResolution(300, 300)]);

    private readonly DeviceModeTicket _tickets = new();

    private sealed class FakeDriver(DeviceMode standard, DeviceMode? edited, string? problem = null) : IPrinterDriver
    {
        public DeviceMode? Offered { get; private set; }

        public IntPtr Owner { get; private set; }

        public bool IsAvailable => true;

        public OperationResult<DeviceMode> Mode(string printer) => OperationResult<DeviceMode>.Ok(standard);

        public PrinterDeviceFacts Facts(string printer) => WindowsPrinterSettingsTests.Facts;

        public OperationResult<DeviceMode> Merge(string printer, DeviceMode mode) => OperationResult<DeviceMode>.Ok(mode);

        public Task<OperationResult<DeviceMode?>> EditAsync(string printer, DeviceMode mode, IntPtr owner)
        {
            (Offered, Owner) = (mode, owner);
            return Task.FromResult(problem is null ? OperationResult<DeviceMode?>.Ok(edited) : OperationResult<DeviceMode?>.Fail(Diagnostic.Error("PRN021", problem)));
        }
    }

    private static DeviceMode Mode(byte mark = 0, short version = 1, short copies = 1)
    {
        var bytes = new byte[Length];
        BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(66), version);
        BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(68), 220);
        BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(70), PrivateLength);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(72), 0x100);
        BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(86), copies);
        bytes[^1] = mark;
        return DeviceMode.From(bytes)!.WithDuplex(1).WithColor(2).WithSource(15).WithResolution(600, 600);
    }

    [Fact]
    public void A_device_mode_describes_the_generic_settings_of_the_printer()
    {
        var read = _tickets.Describe(Mode().WithDuplex(3).WithQuality(-4), Facts);

        Assert.Equal(PrintSides.ShortEdge, read.Sides);
        Assert.Equal("color", read.For(PrinterFeature.Color)!.Current);
        Assert.Equal("Tray 2", read.For(PrinterFeature.Tray)!.Choices[1].Name);
        Assert.Equal("high", read.For(PrinterFeature.Quality)!.Current);
        Assert.Equal(["high", "300x300", "600x600"], read.For(PrinterFeature.Quality)!.Choices.Select(choice => choice.Id));
        Assert.True(_tickets.Describe(Mode(), new PrinterDeviceFacts(false, false, [], [])).IsEmpty);
    }

    [Fact]
    public void A_ticket_keeps_the_private_settings_of_the_driver_and_lays_the_generic_ones_over_them()
    {
        var ticket = new PrinterTicket { Native = Mode(mark: 7, copies: 5).Bytes, Sides = PrintSides.LongEdge }
            .With("color", "monochrome").With("tray", "260").With("quality", "300x300");

        var applied = _tickets.Apply(Mode(), ticket);

        Assert.Equal(7, applied.Bytes.Span[^1]);
        Assert.Equal(((short?)2, (short?)1, (short?)260, (short?)300, (short?)300, (short?)1),
            (applied.Duplex, applied.Color, applied.Source, applied.Quality, applied.VerticalResolution, applied.Copies));
    }

    [Fact]
    public void Settings_kept_from_another_driver_version_are_not_used()
    {
        var applied = _tickets.Apply(Mode(), new PrinterTicket { Native = Mode(mark: 7, version: 2).Bytes });

        Assert.Equal(0, applied.Bytes.Span[^1]);
        Assert.Null(DeviceMode.From(Mode().Bytes.Span[..150]));
    }

    [Fact]
    public void The_page_paper_and_orientation_win_over_the_kept_settings()
    {
        var paged = Mode(mark: 7).WithPaper(new PrintPaper(PrintOrientation.Landscape, 9, 2100, 2970));

        Assert.Equal((2, 9, 2970, 2100, 7), (BinaryPrimitives.ReadInt16LittleEndian(paged.Bytes.Span[76..]), BinaryPrimitives.ReadInt16LittleEndian(paged.Bytes.Span[78..]),
            BinaryPrimitives.ReadInt16LittleEndian(paged.Bytes.Span[80..]), BinaryPrimitives.ReadInt16LittleEndian(paged.Bytes.Span[82..]), paged.Bytes.Span[^1]));
    }

    [Fact]
    public void Colour_choices_carry_no_words_of_their_own_so_the_interface_translates_them()
    {
        var colour = _tickets.Describe(Mode(), new PrinterDeviceFacts(false, true, [], [])).Options.Single(option => option.Feature == PrinterFeature.Color);

        Assert.Equal(["color", "monochrome"], colour.Choices.Select(choice => choice.Name));
    }

    [Fact]
    public async Task An_orientation_chosen_in_the_driver_dialog_comes_back_with_the_ticket()
    {
        var portrait = Mode().WithPaper(new PrintPaper(PrintOrientation.Portrait, 9, 2100, 2970));
        var turned = new WindowsPrinterSettings(new FakeDriver(portrait, portrait.WithPaper(new PrintPaper(PrintOrientation.Landscape, 9, 2100, 2970))), _tickets, NullLogger<WindowsPrinterSettings>.Instance);
        var kept = new WindowsPrinterSettings(new FakeDriver(portrait, portrait), _tickets, NullLogger<WindowsPrinterSettings>.Instance);

        var landscape = (await turned.EditAsync("Office", new PrinterTicket(), 0, TestContext.Current.CancellationToken)).Value!;
        var unchanged = (await kept.EditAsync("Office", new PrinterTicket(), 0, TestContext.Current.CancellationToken)).Value!;

        Assert.Equal<(PrintOrientation?, PrintOrientation?)>((PrintOrientation.Landscape, null), (landscape.Orientation, unchanged.Orientation));
    }

    [Fact]
    public async Task The_driver_dialog_opens_over_the_window_with_the_current_ticket_and_its_answer_is_kept()
    {
        var driver = new FakeDriver(Mode(), Mode(mark: 9).WithDuplex(2).WithColor(1));
        var settings = new WindowsPrinterSettings(driver, _tickets, NullLogger<WindowsPrinterSettings>.Instance);

        var edited = (await settings.EditAsync("Office", new PrinterTicket().With("tray", "260"), 42, TestContext.Current.CancellationToken)).Value!;

        Assert.Equal((42, (short?)260), (driver.Owner, driver.Offered!.Source));
        Assert.Equal<(PrintSides?, string, byte)>((PrintSides.LongEdge, "monochrome", 9), (edited.Sides, edited.Values["color"], edited.Native.Span[^1]));
    }

    [Fact]
    public async Task A_cancelled_driver_dialog_gives_nothing_and_a_failed_one_its_reason()
    {
        var cancelled = await new WindowsPrinterSettings(new FakeDriver(Mode(), null), _tickets, NullLogger<WindowsPrinterSettings>.Instance)
            .EditAsync("Office", new PrinterTicket(), 0, TestContext.Current.CancellationToken);
        var failed = await new WindowsPrinterSettings(new FakeDriver(Mode(), null, "no driver"), _tickets, NullLogger<WindowsPrinterSettings>.Instance)
            .EditAsync("Office", new PrinterTicket(), 0, TestContext.Current.CancellationToken);

        Assert.True(cancelled.Succeeded);
        Assert.Null(cancelled.Value);
        Assert.Equal("PRN021", Assert.Single(failed.Diagnostics).Code);
    }
}
