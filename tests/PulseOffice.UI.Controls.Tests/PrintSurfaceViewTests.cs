using Avalonia.Controls;
using Avalonia.Threading;
using PulseOffice.Foundation.Pages;
using PulseOffice.Localization;
using PulseOffice.Platform;
using PulseOffice.Printing;
using PulseOffice.UI.Controls.Printing;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class PrintSurfaceViewTests
{
    private sealed class Pages(int count) : IPrintableDocument
    {
        public PageSetup Setup { get; } = new() { Paper = new PaperCatalog().Default };

        public int PageCount => count;

        public void PaintPage(int index, IPageCanvas canvas)
        {
        }
    }

    private sealed class DefaultDisplayFonts : PulseOffice.UI.Controls.Fonts.IDisplayFonts
    {
        public Avalonia.Media.FontFamily Resolve(string? family) => Avalonia.Media.FontFamily.Default;

        public string? Effective(string? family) => family;
    }

    private static PrintSurfaceView Surface(Action<PrintChoice>? save = null, IPrinterConfiguration? configuration = null)
    {
        var ranges = new PageRangeParser();
        var request = new PrintPromptRequest(
            [new PrintTarget("office", "Office", true), new PrintTarget("plain", "Plain", false)],
            new PrintCapabilities(true, configuration is not null, false, false, true),
            _ => new Pages(5),
            new PrintImposition(ranges),
            ranges) { SaveDefaults = save, Configuration = configuration };
        return new PrintSurfaceView(request, new TextCatalog(UiLanguage.English), new AvaloniaPageCanvasFactory(new DefaultDisplayFonts()));
    }

    [Fact]
    public Task The_page_range_updates_the_rendered_pages_live() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var view = Surface();
        var window = new Window { Content = view, Width = 1000, Height = 700 };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(5, view.Imposed!.PageCount);
        Assert.Same(view.Imposed, view.Pages.Document);
        view.RangeText = "2-3";
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(2, view.Imposed!.PageCount);
        view.Pages.Move(1);
        Assert.Contains("2", view.Pages.PageLabel, StringComparison.Ordinal);
        view.RangeText = "9";
        Dispatcher.UIThread.RunJobs();
        Assert.False(view.CanPrint);
        window.Close();
    }, CancellationToken.None);

    [Fact]
    public Task Confirm_returns_the_chosen_printer_and_range() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var view = Surface();
        object? result = null;
        view.Completed += (_, value) => result = value;
        view.RangeText = "1";
        view.Confirm();
        var choice = Assert.IsType<PrintChoice>(result);
        Assert.Equal("office", choice.PrinterId);
        Assert.False(choice.ToFile);
        Assert.Equal("1", choice.Options.PageRange);
    }, CancellationToken.None);

    [Fact]
    public Task A_changed_scale_or_fit_reaches_the_built_content_and_an_unchanged_one_does_not() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var built = new List<PrintContent>();
        var ranges = new PageRangeParser();
        var request = new PrintPromptRequest([], new PrintCapabilities(true, false, false, false, true), content =>
        {
            built.Add(content);
            return new Pages(2);
        }, new PrintImposition(ranges), ranges)
        {
            Profile = new PrintProfile(string.Empty, []) { InitialScaling = new PrintScaling(1, null, null) },
        };
        var view = new PrintSurfaceView(request, new TextCatalog(UiLanguage.English), new AvaloniaPageCanvasFactory(new DefaultDisplayFonts()));

        Assert.Null(built[^1].Scaling);
        view.Scaling!.Set(80, 1, 0);
        Assert.Equal(new PrintScaling(0.8, null, null), built[^1].Scaling);
        view.Scaling.Mode = 1;
        Assert.Equal(new PrintScaling(1, 1, null), built[^1].Scaling);
        view.Scaling.Set(80, 2, 3);
        Assert.Equal(new PrintScaling(1, 2, 3), built[^1].Scaling);
    }, CancellationToken.None);

    private sealed class FakeConfiguration : IPrinterConfiguration
    {
        public Dictionary<string, PrinterReading> Readings { get; } = new()
        {
            ["office"] = new(new CupsOptionReader().Read("Duplex/2-Sided: *None DuplexNoTumble DuplexTumble\nColorModel/Color: Gray *RGB\nInputSlot/Source: *Auto Tray2\nStaple/Staple: *None One\n")),
            ["plain"] = new(new CupsOptionReader().Read("ColorModel/Color: *Gray RGB\n")),
        };

        public PrinterEdit Edit { get; set; } = new(null);

        public PrinterTicket? Offered { get; private set; }

        public bool HasNativeDialog => false;

        public IPrinterOptionNames Names { get; } = new PrinterOptionNames(new TextCatalog(UiLanguage.English));

        public PrinterTicket Remembered(string printerId) => printerId == "office"
            ? new PrinterTicket { Sides = PrintSides.ShortEdge }.With("InputSlot", "Tray2").With("Gone", "Away")
            : new PrinterTicket();

        public void Remember(string printerId, PrinterTicket ticket)
        {
        }

        public Task<PrinterReading> DescribeAsync(string printerId, CancellationToken ct = default) => Task.FromResult(Readings[printerId]);

        public Task<PrinterEdit> EditAsync(string printerId, PrinterDescription description, PrinterTicket ticket, IntPtr owner, CancellationToken ct = default)
        {
            Offered = ticket;
            return Task.FromResult(Edit);
        }
    }

    private static PrintChoice Confirmed(PrintSurfaceView view)
    {
        object? result = null;
        view.Completed += (_, value) => result = value;
        view.Confirm();
        return Assert.IsType<PrintChoice>(result);
    }

    [Fact]
    public Task The_remembered_choices_of_the_printer_go_with_the_job_and_stale_ones_do_not() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var choice = Confirmed(Surface(configuration: new FakeConfiguration()));

        Assert.Equal(DuplexMode.ShortEdge, choice.Options.Duplex);
        Assert.Equal(PrintSides.ShortEdge, choice.Ticket.Sides);
        Assert.Equal(new KeyValuePair<string, string>("InputSlot", "Tray2"), Assert.Single(choice.Ticket.Values));
    }, CancellationToken.None);

    [Fact]
    public Task The_answer_of_the_properties_dialog_replaces_the_choices_and_a_cancel_keeps_them() => MacroEventsViewTests.Session.Dispatch(async () =>
    {
        var configuration = new FakeConfiguration();
        var view = Surface(configuration: configuration);
        await view.Device.EditAsync();
        Assert.Equal("Tray2", configuration.Offered!.Values["InputSlot"]);
        Assert.Equal("Tray2", view.Device.Ticket.Values["InputSlot"]);

        configuration.Edit = new PrinterEdit(new PrinterTicket { Sides = PrintSides.LongEdge }.With("Staple", "One"));
        await view.Device.EditAsync();
        var choice = Confirmed(view);

        Assert.Equal(DuplexMode.LongEdge, choice.Options.Duplex);
        Assert.Equal("One", Assert.Single(choice.Ticket.Values).Value);
    }, CancellationToken.None);

    [Fact]
    public Task A_printer_that_cannot_print_on_both_sides_says_so_and_a_pdf_offers_no_printer_settings() => MacroEventsViewTests.Session.Dispatch(async () =>
    {
        var section = new PrintPrinterSection(new FakeConfiguration(), new PrintCapabilities(true, true, false, false, true), new TextCatalog(UiLanguage.English));

        await section.ChooseAsync("plain");
        Assert.False(section.CanDuplex);
        Assert.True(section.CanEdit);
        Assert.Equal("This printer prints on one side only.", section.Note);
        await section.ChooseAsync("office");
        Assert.Equal(DuplexMode.ShortEdge, section.Duplex);
        Assert.Null(section.Note);
        await section.ChooseAsync(null);
        Assert.Equal(DuplexMode.None, section.Duplex);
        Assert.False(section.Properties.IsVisible);
    }, CancellationToken.None);

    [Fact]
    public Task Unread_settings_show_their_reason_and_leave_two_sided_printing_to_the_user() => MacroEventsViewTests.Session.Dispatch(async () =>
    {
        var configuration = new FakeConfiguration();
        configuration.Readings["plain"] = new PrinterReading(null, "no answer");
        var section = new PrintPrinterSection(configuration, new PrintCapabilities(true, true, false, false, true), new TextCatalog(UiLanguage.English));

        await section.ChooseAsync("plain");

        Assert.Equal("no answer", section.Note);
        Assert.True(section.CanDuplex);
        Assert.False(section.CanEdit);
    }, CancellationToken.None);

    [Fact]
    public Task The_settings_dialog_returns_only_what_differs_from_the_printer() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var configuration = new FakeConfiguration();
        var view = new PrinterSettingsView(configuration.Readings["office"].Description!, configuration.Remembered("office"), configuration.Names, new TextCatalog(UiLanguage.English));

        Assert.Equal((PrintSides.ShortEdge, 1), (view.Chosen.Sides, view.Chosen.Values.Count));
        view.Choose("InputSlot", "Auto");
        view.Choose("ColorModel", "Gray");

        Assert.Equal(new KeyValuePair<string, string>("ColorModel", "Gray"), Assert.Single(view.Chosen.Values));
    }, CancellationToken.None);

    [Fact]
    public void Driver_words_are_shown_in_the_interface_language()
    {
        var names = new PrinterOptionNames(new TextCatalog(UiLanguage.Italian));

        Assert.Equal("Bianco e nero", names.Of(new PrinterOptionChoice("monochrome", "monochrome")));
        Assert.Equal("Scala di grigi", names.Of(new PrinterOptionChoice("Gray", "Gray")));
        Assert.Equal("Multi Purpose Adj", names.Of(new PrinterOptionChoice("MultiPurposeAdj", "MultiPurposeAdj")));
        Assert.Equal("Tray 2", names.Of(new PrinterOptionChoice("Tray2", "Tray2")));
        Assert.Equal("301x300dpi", names.Of(new PrinterOptionChoice("301x300dpi", "301x300dpi")));
        Assert.Equal("Cassetto della carta", names.Of(new PrinterOption("InputSlot", "Media Source", PrinterFeature.Tray, [], "Auto")));
    }

    [Fact]
    public void Printer_choices_survive_a_restart_and_the_driver_settings_only_the_session()
    {
        var path = Path.Combine(PulseOffice.Testing.TestTemp.CreateFolder("tickets").FullName, "printers.json");
        var tickets = new JsonPrinterTickets(path, Microsoft.Extensions.Logging.Abstractions.NullLogger<JsonPrinterTickets>.Instance);
        tickets.Remember("office", new PrinterTicket { Sides = PrintSides.LongEdge, Native = new byte[] { 1, 2 } }.With("ColorModel", "Gray"));

        var restarted = new JsonPrinterTickets(path, Microsoft.Extensions.Logging.Abstractions.NullLogger<JsonPrinterTickets>.Instance).For("office");

        Assert.Equal(2, tickets.For("office").Native.Length);
        Assert.Equal((PrintSides.LongEdge, "Gray", 0), (restarted.Sides, restarted.Values["ColorModel"], restarted.Native.Length));
    }
}
