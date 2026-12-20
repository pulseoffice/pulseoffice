using PulseOffice.Document.Commands;
using PulseOffice.UI.Controls.Exchange;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class PasteOptionsOfferTests
{
    private sealed class FixedHistory(UndoStack history) : IPasteHistorySource
    {
        public UndoStack? Current => history;
    }

    [Fact]
    public void ChoosingAnotherFormUndoesThePasteAndAppliesItWhileAnotherEditDismissesTheOffer()
    {
        var history = new UndoStack();
        var content = string.Empty;
        bool Paste(string value)
        {
            var before = content;
            content = value;
            history.Push(new DelegateAction("paste", () => content = value, () => content = before));
            return true;
        }

        var offer = new PasteOptionsOffer(new FixedHistory(history));
        Paste("formatted");
        offer.Offer([new PasteOption("Formatted", string.Empty, () => Paste("formatted")), new PasteOption("Plain", string.Empty, () => Paste("plain"))], 0);

        Assert.True(offer.Choose(1));
        Assert.Equal("plain", content);
        Assert.Single(history.DoneDescriptions);
        Assert.True(offer.IsOffered);

        history.Push(new DelegateAction("typing", () => { }, () => { }));
        Assert.False(offer.IsOffered);
        Assert.False(offer.Choose(0));
    }

    [Fact]
    public Task The_button_sits_next_to_the_pasted_content() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var history = new UndoStack();
        history.Push(new DelegateAction("paste", () => { }, () => { }));
        var offer = new PasteOptionsOffer(new FixedHistory(history));
        var metrics = PulseOffice.UI.Theming.DesignTokens.For(PulseOffice.UI.Theming.InterfaceDensity.Compact);
        var button = new PasteOptionsButton(offer, new PulseOffice.Localization.TextCatalog(), null, metrics);
        var host = new Avalonia.Controls.Border { Width = 400, Height = 300 };
        var area = new Avalonia.Controls.Panel { Children = { host, button } };
        var window = new Avalonia.Controls.Window { Width = 400, Height = 300, Content = area };
        window.Show();

        offer.Offer([new PasteOption("A", string.Empty, () => true), new PasteOption("B", string.Empty, () => true)], 0,
            new PulseOffice.UI.Controls.Formatting.ObjectPlace(host, new Avalonia.Rect(100, 50, 40, 20)));
        button.Follow();

        Assert.Equal(Avalonia.Layout.HorizontalAlignment.Left, button.HorizontalAlignment);
        Assert.Equal(new Avalonia.Thickness(142, 72, 0, 0), button.Margin);

        offer.Dismiss();
        button.Follow();
        Assert.Equal(Avalonia.Layout.HorizontalAlignment.Right, button.HorizontalAlignment);
        window.Close();
    }, CancellationToken.None);
}
