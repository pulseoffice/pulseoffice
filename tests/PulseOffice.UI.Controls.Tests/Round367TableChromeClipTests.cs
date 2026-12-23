using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Tables;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class Round367TableChromeClipTests
{
    [Fact]
    public Task The_table_chrome_is_clipped_to_the_scrolled_viewport() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var chrome = new TableEdgeChrome(new TextCatalog(UiLanguage.English));
        var host = new Border { Width = 200, Height = 2000 };
        var scroller = new ScrollViewer { Content = host, Height = 300 };
        new Window { Content = scroller, Height = 300 }.Show();
        Dispatcher.UIThread.RunJobs();
        scroller.Offset = new Vector(0, 500);
        Dispatcher.UIThread.RunJobs();

        chrome.Show(host, new Rect(10, 100, 100, 1500), new TableEdgeActions(() => { }, () => { }));

        var visible = Assert.NotNull(chrome.VisibleArea);
        Assert.Equal(500, visible.Y, 1);
        Assert.Equal(300, visible.Height, 1);
    }, TestContext.Current.CancellationToken);
}
