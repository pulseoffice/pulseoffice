using PulseOffice.Localization;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class Round375TabbedLabelColumnTests
{
    [Fact]
    public Task Every_tab_of_a_tabbed_form_shares_the_widest_label_column() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var forms = new TabbedForms(null!, new TextCatalog(UiLanguage.Italian));

        var (_, panels) = forms.Build(
        [
            new FormTab("Uno", string.Empty, [new TextField("a", "Etichetta molto lunga del primo foglio")]),
            new FormTab("Due", string.Empty, [new TextField("b", "Breve")]),
        ]);

        var minimums = panels.SelectMany(panel => panel.Layout.Sections).SelectMany(section => section.Rows).Select(row => row.LabelColumnMinimum).ToList();
        Assert.True(minimums[0] > 0);
        Assert.All(minimums, minimum => Assert.Equal(minimums[0], minimum));
    }, CancellationToken.None);
}
