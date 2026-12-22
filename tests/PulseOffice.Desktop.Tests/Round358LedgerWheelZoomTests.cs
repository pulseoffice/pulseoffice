using Avalonia.Threading;
using Avalonia.VisualTree;
using PulseOffice.Foundation.Modules;
using PulseOffice.Sheets.UI;
using PulseOffice.UI.Controls.Services;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class Round358LedgerWheelZoomTests(HeadlessDesktopSession headless)
{
    [Fact]
    public Task A_zoom_changed_on_the_grid_refreshes_the_status_bar_and_ribbon_state() => headless.Session.Dispatch(async () =>
    {
        await using var suite = await new ExchangeSuiteFactory().Open();
        suite.Activate(ModuleKind.Sheets);
        Dispatcher.UIThread.RunJobs();
        var grid = suite.Document(ModuleKind.Sheets).View.GetVisualDescendants().OfType<SheetGridView>().First();
        var notified = 0;
        suite.Service<IRibbonStateNotifier>().StateChanged += (_, _) => notified++;

        grid.Zoom = 1.4;

        Assert.True(notified > 0);
        Assert.Equal(1.4, suite.Ledger.Zoom, 3);
    }, CancellationToken.None);
}
