using PulseOffice.Testing;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class IssueFiveSheetTabTests
{
    private static readonly UiThreadSession Session = UiThreadSession.StartNew(typeof(LedgerHeadlessApp));

    [Fact]
    public Task Previous_and_next_sheet_skip_hidden_sheets_and_stop_at_the_ends() => Session.Dispatch(() =>
    {
        var workbook = Workbook.CreateDefault();
        workbook.AddSheet("Hidden").IsHidden = true;
        workbook.AddSheet("Last");
        var strip = new SheetTabStrip(DesignTokens.For(InterfaceDensity.Compact));
        var chosen = new List<int>();
        strip.SheetChosen += (_, index) => chosen.Add(index);
        strip.Show(workbook.Sheets, 0);

        strip.StepSheet(1);
        strip.StepSheet(-1);
        strip.Show(workbook.Sheets, 2);
        strip.StepSheet(1);
        strip.StepSheet(-1);

        Assert.Equal([2, 0], chosen);
    }, TestContext.Current.CancellationToken);
}
