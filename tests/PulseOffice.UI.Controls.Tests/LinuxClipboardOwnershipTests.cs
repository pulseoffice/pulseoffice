using Avalonia.Controls;
using PulseOffice.Exchange;
using PulseOffice.Platform;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Text;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class LinuxClipboardOwnershipTests
{
    private sealed class Owner : IClipboardOwner
    {
        public bool IsAvailable => true;

        public bool Owns { get; set; }

        public string? Text { get; private set; }

        public IReadOnlyDictionary<string, byte[]> Targets { get; private set; } = new Dictionary<string, byte[]>();

        public void Own(string text, IReadOnlyDictionary<string, byte[]> targets)
        {
            Text = text;
            Targets = targets;
            Owns = true;
        }
    }

    private sealed class Formats : IRichClipboardFormatsProvider
    {
        public IRichClipboardFormats Current { get; } = new NamedClipboardFormats("text/html", "text/rtf");
    }

    private sealed class Primary : ISelectionClipboard
    {
        public List<string> Offered { get; } = [];

        public bool IsAvailable => true;

        public void Offer(string text) => Offered.Add(text);

        public Task<string?> ReadAsync(CancellationToken ct = default) => Task.FromResult<string?>("pasted");
    }

    [Fact]
    public async Task Copied_text_is_served_by_our_own_clipboard_owner_with_the_rich_targets()
    {
        var owner = new Owner();
        var transfers = new ExchangeDataTransfers(new Formats());
        var clipboard = new SystemClipboard(() => null, transfers, owner, transfers);
        IReadOnlyList<ExchangeRepresentation> copied =
            [ExchangeRepresentation.OfText(ExchangeFlavor.Text, "città"), ExchangeRepresentation.OfText(ExchangeFlavor.Html, "<b>città</b>")];

        await clipboard.WriteAsync(copied, TestContext.Current.CancellationToken);

        Assert.Equal("città", owner.Text);
        Assert.True(owner.Targets.ContainsKey("text/html"));
        Assert.Same(copied, await clipboard.ReadAsync(TestContext.Current.CancellationToken));
        owner.Owns = false;
        Assert.Empty(await clipboard.ReadAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public Task Selecting_text_in_a_text_box_offers_it_as_the_primary_selection() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var primary = new Primary();
        var box = new TextBox { Text = "alpha beta" };
        new TextBoxPrimarySelection(primary).Attach(box);

        box.SelectionStart = 0;
        box.SelectionEnd = 5;

        Assert.Equal(["alpha"], primary.Offered);
    }, TestContext.Current.CancellationToken);
}
