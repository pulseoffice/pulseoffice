using PulseOffice.Document.Commands;
using PulseOffice.UI.Controls.Exchange;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class Round361PasteOptionsWindowTests
{
    private sealed class FixedHistory(UndoStack history) : IPasteHistorySource
    {
        public UndoStack? Current => history;
    }

    [Fact]
    public Task Only_the_window_that_pasted_shows_the_offer() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var history = new UndoStack();
        history.Push(new DelegateAction("paste", () => { }, () => { }));
        var offer = new PasteOptionsOffer(new FixedHistory(history));
        var pasting = new PasteOptionsButton(offer, new PulseOffice.Localization.TextCatalog(), null, () => ReferenceEquals(offer.History, history));
        var other = new PasteOptionsButton(offer, new PulseOffice.Localization.TextCatalog(), null, () => false);

        offer.Offer([new PasteOption("A", string.Empty, () => true), new PasteOption("B", string.Empty, () => true)], 0);
        pasting.Follow();
        other.Follow();

        Assert.True(pasting.IsVisible);
        Assert.False(other.IsVisible);
    }, TestContext.Current.CancellationToken);
}
