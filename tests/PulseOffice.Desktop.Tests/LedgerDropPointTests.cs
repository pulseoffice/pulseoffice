using Avalonia;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PulseOffice.Foundation.Modules;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.UI;
using PulseOffice.UI.Controls.Services;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class LedgerDropPointTests(HeadlessDesktopSession headless)
{
    [Fact]
    public Task A_drop_aims_the_ledger_selection_at_the_cell_under_the_pointer() => headless.Session.Dispatch(async () =>
    {
        await using var suite = await new ExchangeSuiteFactory().Open();
        suite.Activate(ModuleKind.Sheets);
        Dispatcher.UIThread.RunJobs();
        var view = suite.Document(ModuleKind.Sheets).View;
        var grid = view.GetVisualDescendants().OfType<SheetGridView>().First();
        var target = new CellAddress(4, 2);
        var centre = grid.CellBounds(target).Center;

        ((IDropPointTarget)view).AimDrop(grid.TranslatePoint(centre, view)!.Value);

        Assert.Equal(target, suite.Ledger.Selection.Start);
    }, CancellationToken.None);
}
