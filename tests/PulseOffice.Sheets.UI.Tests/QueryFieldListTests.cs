using PulseOffice.Data.UI;
using PulseOffice.Localization;
using PulseOffice.Testing;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class QueryFieldListTests
{
    private static readonly UiThreadSession Session = UiThreadSession.StartNew(typeof(LedgerHeadlessApp));

    [Fact]
    public Task Unticking_columns_narrows_the_kept_list_and_all_restores_it() => Session.Dispatch(() =>
    {
        var list = new QueryFieldList(new TextCatalog(UiLanguage.English));
        var changes = 0;
        list.Changed += (_, _) => changes++;
        list.Show(["a", "b", "c"], true);

        list.Columns[1].IsChecked = false;
        Assert.Equal([0, 2], list.Kept);
        list.Columns[0].IsChecked = false;
        list.Columns[2].IsChecked = false;
        Assert.Empty(list.Kept);

        list.Show(["a", "b"], true);
        Assert.Equal([0, 1], list.Kept);
        Assert.True(changes >= 4);
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task Columns_that_cannot_be_chosen_stay_ticked_and_disabled() => Session.Dispatch(() =>
    {
        var list = new QueryFieldList(new TextCatalog(UiLanguage.English));
        list.Show(["x", "x"], false);

        Assert.All(list.Columns, box => Assert.False(box.IsEnabled));
        Assert.Equal([0, 1], list.Kept);
    }, TestContext.Current.CancellationToken);
}
