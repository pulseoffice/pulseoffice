using Avalonia;
using Avalonia.Controls;
using PulseOffice.Localization;
using PulseOffice.Testing;
using PulseOffice.UI.Controls.Tables;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class Round388TableSizeSegmentTests
{
    private static UiThreadSession Session => MacroEventsViewTests.Session;

    [Fact]
    public Task A_column_bar_is_drawn_only_along_the_border_segments_that_exist() => Session.Dispatch(() =>
    {
        var chrome = new TableEdgeChrome(new TextCatalog(UiLanguage.English));
        chrome.Show(new Border(), new Rect(0, 0, 200, 90), new TableEdgeActions(() => { }, () => { })
        {
            Grid = new TableEdgeGrid([new TableEdgeLine(0, 100, 100) { Segments = [new TableEdgeSegment(30, 90)] }], []),
            ResizeColumn = (_, _) => { },
        });

        var bar = Assert.Single(chrome.SizeHandles);
        Assert.Equal(60, bar.Height);
        Assert.Equal(30, Canvas.GetTop(bar));
        return Task.CompletedTask;
    }, CancellationToken.None);
}
