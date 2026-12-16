using System.Globalization;
using PulseOffice.Sheets.UI.DataDialogs;
using PulseOffice.Testing;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class DataFormSearchTests
{
    private static readonly UiThreadSession Session = UiThreadSession.StartNew(typeof(LedgerHeadlessApp));

    private static readonly DataFormMatcher Matcher = new(CultureInfo.InvariantCulture);

    private static DataFormModel Model() => new(["Name", "Age"], [["Anna", "31"], ["Bruno", "45"], ["Carla", "28"]]);

    [Theory]
    [InlineData("ann", "", true)]
    [InlineData("zzz", "", false)]
    [InlineData("", ">30", true)]
    [InlineData("", "<30", false)]
    [InlineData("", "<>31", false)]
    [InlineData("", "=31", true)]
    public void Query_and_criteria_both_have_to_hold(string query, string age, bool expected) =>
        Assert.Equal(expected, Matcher.Matches(["Anna", "31"], query, ["", age]));

    [Fact]
    public void Find_wraps_around_and_skips_the_new_record()
    {
        var model = Model();
        model.Move(2);

        Assert.Equal(0, model.Find(record => record[0].StartsWith('A'), 1));
        Assert.Equal(1, model.Find(record => record[0].StartsWith('B'), -1));
        model.Append();
        Assert.Null(model.Find(record => record[0].Length == 0, 1));
    }

    [Fact]
    public Task Criteria_entered_in_the_fields_find_the_record_without_editing_it() => Session.Dispatch(() =>
    {
        var view = new DataFormView(new LedgerDialogKit(
            new PulseOffice.Localization.TextCatalog(PulseOffice.Localization.UiLanguage.English), new PulseOffice.UI.Icons.IconCatalog(),
            new PulseOffice.UI.Controls.Dialogs.HelpTextSplitter()), Model(), Matcher);

        view.Criteria.IsChecked = true;
        view.Fields[1].Text = ">40";
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        Assert.True(view.FindNext(1));
        Assert.Equal(1, view.Model.Position);
        Assert.Equal("Bruno", view.Fields[0].Text);
        Assert.Empty(view.Model.Edits());
        view.Search.Text = "nobody";
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        Assert.False(view.FindNext(1));
        Assert.Equal("No matching record", view.FoundText);
    }, TestContext.Current.CancellationToken);
}
