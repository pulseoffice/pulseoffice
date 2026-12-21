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

    [Fact]
    public Task The_cell_editor_follows_its_cell_while_the_sheet_scrolls() => headless.Session.Dispatch(async () =>
    {
        await using var suite = await new ExchangeSuiteFactory().Open();
        suite.Activate(ModuleKind.Sheets);
        Dispatcher.UIThread.RunJobs();
        var view = suite.Document(ModuleKind.Sheets).View;
        var grid = view.GetVisualDescendants().OfType<SheetGridView>().First();
        grid.Focus();
        grid.RaiseEvent(new Avalonia.Input.TextInputEventArgs { RoutedEvent = Avalonia.Input.InputElement.TextInputEvent, Text = "a" });
        var editor = view.GetVisualDescendants().OfType<Avalonia.Controls.TextBox>().Single(box => box.IsVisible && box.Parent is Avalonia.Controls.Canvas);
        var top = Avalonia.Controls.Canvas.GetTop(editor);

        grid.ScrollPosition = new Vector(0, 440);
        Assert.Equal(top - 440, Avalonia.Controls.Canvas.GetTop(editor), 1);
        Assert.Equal(0, editor.Opacity);
        Assert.Equal("a", editor.Text);

        editor.Text = "ab";
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(1, editor.Opacity);
        Assert.Equal(top, Avalonia.Controls.Canvas.GetTop(editor), 1);
        editor.RaiseEvent(new Avalonia.Input.KeyEventArgs { RoutedEvent = Avalonia.Input.InputElement.KeyDownEvent, Key = Avalonia.Input.Key.Escape });
    }, CancellationToken.None);
}
