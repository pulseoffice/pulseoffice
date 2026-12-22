using Avalonia;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.UI;
using PulseOffice.Sheets.UI.DataDialogs;
using PulseOffice.Sheets.Values;
using PulseOffice.Testing;
using PulseOffice.UI.Controls;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class AutoFilterPopupAnswerTests(HeadlessDesktopSession headless)
{
    private UiThreadSession Session => headless.Session;

    private static (Workbook Workbook, CellRange Range) Table()
    {
        var workbook = Workbook.CreateDefault();
        var sheet = workbook.Sheets[0];
        sheet.SetValue(new CellAddress(0, 0), CellValue.Text("Score"));
        for (var row = 1; row <= 4; row++) sheet.SetValue(new CellAddress(row, 0), CellValue.Number(row * 10));
        var range = new CellRange(CellAddress.First, new CellAddress(4, 0));
        sheet.AutoFilter.Activate(range);
        return (workbook, range);
    }

    private static LedgerDialogKit Kit() => new(
        new PulseOffice.Localization.TextCatalog(PulseOffice.Localization.UiLanguage.English), new PulseOffice.UI.Icons.IconCatalog(), new PulseOffice.UI.Controls.Dialogs.HelpTextSplitter());

    [Fact]
    public Task The_popup_answers_with_the_choice_and_with_nothing_when_closed() => Session.Dispatch(async () =>
    {
        var (workbook, range) = Table();
        var facts = new FilterColumnFactsReader().Read(workbook.Sheets[0], range, 0, true, null);
        var host = new Border { Width = 200, Height = 100 };
        var window = new Window { Content = host };
        window.Show();
        var popup = new AnchoredPanelPopup();

        var view = new FilterMenuView("Score", facts, null, Kit(), new FilterCriteriaCodec());
        var answer = popup.ShowAsync(new AnchoredPanelRequest(host, new Rect(0, 0, 16, 16), "Score"), view);
        Assert.True(popup.IsOpen);
        var apply = view.Footer!.GetLogicalDescendants().OfType<Button>().Single(button => button.IsDefault);
        apply.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        Assert.IsType<FilterChoice>(await answer);
        Assert.False(popup.IsOpen);

        var dismissed = popup.ShowAsync(new AnchoredPanelRequest(host, new Rect(0, 0, 16, 16), "Score"), new FilterMenuView("Score", facts, null, Kit(), new FilterCriteriaCodec()));
        popup.Close();
        Assert.Null(await dismissed);
        window.Close();
    }, CancellationToken.None);

    [Fact]
    public Task The_filter_menu_opens_with_the_focus_in_its_search_box() => Session.Dispatch(() =>
    {
        var (workbook, range) = Table();
        var facts = new FilterColumnFactsReader().Read(workbook.Sheets[0], range, 0, true, null);
        var host = new Border { Width = 200, Height = 100 };
        var window = new Window { Content = host };
        window.Show();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        var popup = new AnchoredPanelPopup();
        var view = new FilterMenuView("Score", facts, null, Kit(), new FilterCriteriaCodec());

        _ = popup.ShowAsync(new AnchoredPanelRequest(host, new Rect(0, 0, 16, 16), "Score"), view);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        Assert.True(view.Search.Input.IsFocused);
        popup.Close();
        window.Close();
        return Task.CompletedTask;
    }, CancellationToken.None);
}
