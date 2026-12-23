using Avalonia;
using Avalonia.Controls;
using PulseOffice.Localization;
using PulseOffice.Testing;
using PulseOffice.UI.Controls.Tables;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class Round384TableSizeHandleTests
{
    private static UiThreadSession Session => MacroEventsViewTests.Session;

    [Fact]
    public Task Resize_bars_stay_invisible_over_the_table_until_pointed_at() => Session.Dispatch(() =>
    {
        var chrome = new TableEdgeChrome(new TextCatalog(UiLanguage.English));
        chrome.Show(new Border(), new Rect(0, 0, 200, 100), new TableEdgeActions(() => { }, () => { })
        {
            Grid = new TableEdgeGrid([new TableEdgeLine(0, 100, 100)], [new TableEdgeLine(0, 50, 50)]),
            ResizeColumn = (_, _) => { },
            ResizeRow = (_, _) => { },
        });

        Assert.Equal(2, chrome.SizeHandles.Count);
        Assert.All(chrome.SizeHandles, handle => Assert.Equal(0, handle.Opacity));
        return Task.CompletedTask;
    }, CancellationToken.None);
}
