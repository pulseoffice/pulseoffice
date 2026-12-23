using System.Globalization;
using Avalonia.Threading;
using PulseOffice.Sheets.Formatting;
using PulseOffice.Sheets.UI.DataDialogs;
using PulseOffice.Testing;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class Round390DialogNumbersTests
{
    private static readonly UiThreadSession Session = UiThreadSession.StartNew(typeof(LedgerHeadlessApp));

    private sealed class Cells : PulseOffice.UI.Controls.IReferenceSource
    {
        public bool IsValid(string text) => text.Length > 0;

        public PulseOffice.UI.Controls.References.IReferencePicker? Picker => null;
    }

    private sealed class FixedProbe : IGoalSeekProbe
    {
        public GoalSeekProbe Probe(GoalSeekChoice choice, bool solve) => new(null, "=J1*10", "10", "J1", "1", Solvable: false);
    }

    [Fact]
    public Task Goal_seek_reads_a_grouped_italian_number_and_shows_a_bad_one_under_its_own_field() => Session.Dispatch(new Action(() =>
    {
        var italian = new FixedSpreadsheetLocale(CultureInfo.GetCultureInfo("it-IT"));
        var kit = new LedgerDialogKit(new PulseOffice.Localization.TextCatalog(PulseOffice.Localization.UiLanguage.Italian), new PulseOffice.UI.Icons.IconCatalog(),
            new PulseOffice.UI.Controls.Dialogs.HelpTextSplitter(), italian, new CellInputRecognizer(italian));
        var view = new GoalSeekView(kit, new FixedProbe(), "J2", new Cells(), new PulseOffice.UI.Controls.Preview.DispatcherDebounceTimerFactory());
        view.VariableCell.Text = "J1";

        view.Target.Text = "1.234,5";
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(1234.5, view.Choice!.Target);
        Assert.Equal(string.Empty, view.TargetProblem);

        view.Target.Text = "mille";
        Dispatcher.UIThread.RunJobs();
        Assert.Null(view.Choice);
        Assert.NotEmpty(view.TargetProblem);
        Assert.False(view.ShowsProblem);
        Assert.False(view.CanConfirm);
    }), TestContext.Current.CancellationToken);
}
