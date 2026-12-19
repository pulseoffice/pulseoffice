using PulseOffice.Sheets.Addressing;
using PulseOffice.Testing;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class GuiBatteryL31FilterMenuTests
{
    private static (Worksheet Sheet, CellRange Range) Table()
    {
        var sheet = Workbook.CreateDefault().Sheets[0];
        string[] groups = ["a", "b", "a", "b"];
        double[] scores = [10, 60, 70, 80];
        sheet.SetValue(new PulseOffice.Sheets.Addressing.CellAddress(0, 0), PulseOffice.Sheets.Values.CellValue.Text("Group"));
        sheet.SetValue(new PulseOffice.Sheets.Addressing.CellAddress(0, 1), PulseOffice.Sheets.Values.CellValue.Text("Score"));
        for (var row = 0; row < groups.Length; row++)
        {
            sheet.SetValue(new PulseOffice.Sheets.Addressing.CellAddress(row + 1, 0), PulseOffice.Sheets.Values.CellValue.Text(groups[row]));
            sheet.SetValue(new PulseOffice.Sheets.Addressing.CellAddress(row + 1, 1), PulseOffice.Sheets.Values.CellValue.Number(scores[row]));
        }
        var range = new CellRange(PulseOffice.Sheets.Addressing.CellAddress.First, new PulseOffice.Sheets.Addressing.CellAddress(4, 1));
        sheet.AutoFilter.Activate(range);
        return (sheet, range);
    }

    [Fact]
    public void The_live_count_follows_the_other_column_filters_and_the_condition_being_typed()
    {
        var (sheet, range) = Table();
        sheet.AutoFilter.Set(new ColumnFilter(0) { AllowedValues = new HashSet<string> { "b" } });
        var preview = new PulseOffice.Sheets.UI.DataDialogs.FilterMenuPreviews().For(sheet, range, 1, true, null);

        Assert.Equal(2, preview.ShownRows(new ColumnFilter(1)));
        Assert.Equal(1, preview.ShownRows(new ColumnFilter(1) { Criteria = ">70" }));
        Assert.Equal(1, preview.ShownRows(new ColumnFilter(1) { Top = new TopItemsCriterion(false, false, 1) }));
    }

    [Fact]
    public void The_value_list_reflects_a_text_condition_and_keeps_it_as_a_condition()
    {
        var (sheet, range) = Table();
        var current = new ColumnFilter(0) { Criteria = "=a" };
        var preview = new PulseOffice.Sheets.UI.DataDialogs.FilterMenuPreviews().For(sheet, range, 0, true, null);
        var facts = new PulseOffice.Sheets.UI.DataDialogs.FilterColumnFactsReader().Read(sheet, range, 0, true, null);

        var model = new PulseOffice.Sheets.UI.DataDialogs.FilterMenuModel(facts, current, preview.PassingValues(current));

        Assert.Equal([true, false], [.. model.Items.Select(item => item.Chosen)]);
        Assert.Null(model.Allowed());
        model.Choose(model.Items[1], true);
        Assert.Null(model.Allowed());
        model.Choose(model.Items[0], false);
        Assert.Equal(["b"], [.. model.Allowed()!]);
    }

    private static readonly UiThreadSession Session = UiThreadSession.StartNew(typeof(LedgerHeadlessApp));

    [Fact]
    public Task The_dropdown_offers_top_items_and_keeps_a_stored_one() => Session.Dispatch(() =>
    {
        var (sheet, range) = Table();
        var facts = new PulseOffice.Sheets.UI.DataDialogs.FilterColumnFactsReader().Read(sheet, range, 1, true, null);
        var kit = new PulseOffice.Sheets.UI.DataDialogs.LedgerDialogKit(
            new PulseOffice.Localization.TextCatalog(PulseOffice.Localization.UiLanguage.English), new PulseOffice.UI.Icons.IconCatalog(), new PulseOffice.UI.Controls.Dialogs.HelpTextSplitter());
        var stored = new ColumnFilter(1) { Top = new TopItemsCriterion(true, true, 25) };
        var counted = new List<FilterChoice>();

        var view = new FilterMenuView("Score", facts, stored, kit, new PulseOffice.Sheets.UI.DataDialogs.FilterCriteriaCodec(), preview: choice => { counted.Add(choice); return 0; });

        Assert.Equal(stored.Top, view.Choice.Top);
        view.TopMode.SelectedIndex = 1;
        view.TopCount.Value = 3;
        view.TopUnit.SelectedIndex = 0;
        Assert.Equal(new TopItemsCriterion(false, false, 3), view.Choice.Top);
        Assert.Equal(new TopItemsCriterion(false, false, 3), counted[^1].Top);
        view.TopMode.SelectedIndex = 0;
        Assert.Null(view.Choice.Top);
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task The_dropdown_offers_a_single_between_condition_and_average_filters() => Session.Dispatch(() =>
    {
        var (sheet, range) = Table();
        var facts = new PulseOffice.Sheets.UI.DataDialogs.FilterColumnFactsReader().Read(sheet, range, 1, true, null);
        var kit = new PulseOffice.Sheets.UI.DataDialogs.LedgerDialogKit(
            new PulseOffice.Localization.TextCatalog(PulseOffice.Localization.UiLanguage.English), new PulseOffice.UI.Icons.IconCatalog(), new PulseOffice.UI.Controls.Dialogs.HelpTextSplitter());
        var stored = new ColumnFilter(1) { Criteria = ">=20", SecondCriteria = "<=70", Join = CriteriaJoin.And };

        var view = new FilterMenuView("Score", facts, stored, kit, new PulseOffice.Sheets.UI.DataDialogs.FilterCriteriaCodec());

        Assert.True(view.BetweenUpper.IsVisible);
        Assert.Equal("70", view.BetweenUpper.Text);
        view.BetweenUpper.Text = "75";
        Assert.Equal((">=20", "<=75", CriteriaJoin.And), (view.Choice.Criteria, view.Choice.SecondCriteria, view.Choice.Join));
        view.TopMode.SelectedIndex = 4;
        Assert.Equal(AverageFilter.Below, view.Choice.Average);
        Assert.Null(view.Choice.Top);
    }, TestContext.Current.CancellationToken);
}
