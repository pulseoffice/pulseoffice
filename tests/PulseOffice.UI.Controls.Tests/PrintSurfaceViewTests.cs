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

    private static PrintSurfaceView Surface(Action<PrintChoice>? save = null)
    {
        var ranges = new PageRangeParser();
        var request = new PrintPromptRequest(
            [new PrintTarget("office", "Office", true)],
            new PrintCapabilities(true, false, false, false, true),
            _ => new Pages(5),
            new PrintImposition(ranges),
            ranges) { SaveDefaults = save };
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
}
