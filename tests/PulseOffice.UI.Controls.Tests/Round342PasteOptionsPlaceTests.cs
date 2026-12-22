using PulseOffice.Document.Commands;
using PulseOffice.Foundation.Modules;
using PulseOffice.UI.Controls.Exchange;
using PulseOffice.UI.Controls.Formatting;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class Round342PasteOptionsPlaceTests
{
    private sealed class FixedHistory(UndoStack history) : IPasteHistorySource
    {
        public UndoStack? Current => history;
    }

    [Fact]
    public void The_offer_follows_the_pasted_place_as_the_view_scrolls()
    {
        var host = new Avalonia.Controls.Border();
        var rect = new Avalonia.Rect(10, 10, 20, 20);
        var offer = new PasteOptionsOffer(new FixedHistory(new UndoStack()));

        offer.Offer([new PasteOption("A", string.Empty, () => true), new PasteOption("B", string.Empty, () => true)], 0,
            new PastedContentPlace(ModuleKind.Sheets, () => new ObjectPlace(host, rect)));
        rect = new Avalonia.Rect(10, -200, 20, 20);

        Assert.Equal(-200, offer.Place!.Bounds.Y);
    }
}
