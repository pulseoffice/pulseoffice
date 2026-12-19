using Avalonia.Controls;
using Avalonia.Threading;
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

        public bool Owns { get; set; }

        public void Offer(string text)
        {
            Offered.Add(text);
            Owns = true;
        }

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
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(["alpha"], primary.Offered);
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task The_same_selection_is_offered_again_once_another_client_took_the_primary_selection() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var primary = new Primary();
        var box = new TextBox { Text = "alpha beta" };
        new TextBoxPrimarySelection(primary).Attach(box);

        box.SelectionStart = 0;
        box.SelectionEnd = 5;
        Dispatcher.UIThread.RunJobs();
        box.SelectionEnd = 0;
        Dispatcher.UIThread.RunJobs();
        box.SelectionEnd = 5;
        Dispatcher.UIThread.RunJobs();
        primary.Owns = false;
        box.SelectionEnd = 0;
        Dispatcher.UIThread.RunJobs();
        box.SelectionEnd = 5;
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(["alpha", "alpha"], primary.Offered);
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task A_selection_that_passes_within_one_dispatch_is_not_offered() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var primary = new Primary();
        var box = new TextBox { Text = "a" };
        new TextBoxPrimarySelection(primary).Attach(box);

        box.SelectionStart = 1;
        box.SelectionEnd = 1;
        Dispatcher.UIThread.RunJobs();

        Assert.Empty(primary.Offered);
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task A_middle_click_paste_goes_to_the_clicked_place_and_does_not_take_the_primary_selection() => MacroEventsViewTests.Session.Dispatch(async () =>
    {
        var primary = new Primary();
        var box = new TextBox { Text = "alpha beta" };
        var selection = new TextBoxPrimarySelection(primary);
        selection.Attach(box);

        await selection.PasteAsync(box, 5);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal("alphapasted beta", box.Text);
        Assert.Equal(11, box.CaretIndex);
        Assert.Empty(primary.Offered);
    }, TestContext.Current.CancellationToken);
}
