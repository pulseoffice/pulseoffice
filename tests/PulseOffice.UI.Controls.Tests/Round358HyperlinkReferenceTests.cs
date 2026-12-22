using PulseOffice.Localization;
using PulseOffice.UI.Controls.Links;
using PulseOffice.UI.Icons;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class Round358HyperlinkReferenceTests
{
    private static readonly TextCatalog Texts = new(UiLanguage.Italian);

    private static readonly LinkPlace Sheet = new("Foglio1", "#Foglio1.A1", "link.place.sheet") { ReferenceBase = "#Foglio1." };

    private static LinkRequest Request(string address) => new("command.ledger.insert.hyperlink.title")
    {
        Address = address,
        Places = [Sheet],
        AcceptsReference = reference => reference.Trim() is "D10" or "B2:C4",
        TypedPlace = typed => typed == "Foglio1!B2:C4" ? (Sheet, "B2:C4") : null,
    };

    private static HyperlinkView View(string address) => new(Request(address), new HyperlinkServices(new LinkAddresses(), Texts, new IconCatalog(), null));

    [Fact]
    public Task A_sheet_place_takes_a_cell_reference() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var view = View(string.Empty);
        view.SelectKind(LinkKind.Place);
        view.Places.SelectedItem = Sheet;
        view.ReferenceBox.Text = "D10";

        Assert.Equal("#Foglio1.D10", view.Address);
        view.ReferenceBox.Text = "ZZZZ";
        Assert.Equal(string.Empty, view.Address);
    }, CancellationToken.None);

    [Fact]
    public Task An_existing_cell_link_reopens_on_its_sheet_and_reference() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var view = View("#Foglio1.D10");

        Assert.Same(Sheet, view.Places.SelectedItem);
        Assert.Equal("D10", view.ReferenceBox.Text);
    }, CancellationToken.None);

    [Fact]
    public Task A_typed_sheet_and_reference_is_a_place() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var view = View(string.Empty);
        view.SelectKind(LinkKind.Place);
        view.SearchBox.Text = "Foglio1!B2:C4";

        Assert.Equal("#Foglio1.B2:C4", view.Address);
    }, CancellationToken.None);
}
