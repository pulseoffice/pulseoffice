using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.UI.DataDialogs;
using PulseOffice.Sheets.Values;
using PulseOffice.Testing;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class AutoFilterPopupTests
{
    private static readonly UiThreadSession Session = UiThreadSession.StartNew(typeof(LedgerHeadlessApp));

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
    public Task Only_the_sections_the_stored_filter_uses_start_unfolded() => Session.Dispatch(() =>
    {
        var (workbook, range) = Table();
        var facts = new FilterColumnFactsReader().Read(workbook.Sheets[0], range, 0, true, null);

        var view = new FilterMenuView("Score", facts, new ColumnFilter(0) { Top = new TopItemsCriterion(true, false, 2) }, Kit(), new FilterCriteriaCodec());

        Assert.Equal([false, true], [.. view.Folds.Select(fold => fold.IsExpanded)]);
    }, TestContext.Current.CancellationToken);

    [Fact]
    public void Advanced_filter_conditions_count_the_rows_they_keep()
    {
        var (workbook, _) = Table();
        var probe = new SheetAdvancedFilterProbe(workbook, 0, new SheetFilterService(), new SheetRangeReferences());

        var result = probe.Probe(new AdvancedFilterChoice("A1:A5", string.Empty, false, string.Empty)
        {
            Conditions = [new StandardFilterRow(FilterJoin.And, 0, FilterCondition.Greater, "20")],
        });

        Assert.Equal(["Score"], probe.Fields("A1:A5"));
        Assert.Equal(2, result.Passing);
        Assert.Equal(4, result.Total);
    }
}
