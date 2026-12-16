using Avalonia.Controls;
using PulseOffice.Localization;
using PulseOffice.Testing;
using PulseOffice.UI.Controls.Popovers;
using PulseOffice.UI.Controls.Services;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class PopoverServiceTests
{
    private static UiThreadSession Session => MacroEventsViewTests.Session;

    [Fact]
    public Task An_anchor_is_forgotten_when_stale_or_detached() => Session.Dispatch(() =>
    {
        long now = 0;
        var anchor = new PromptAnchor(() => now);
        anchor.Note(new Button());

        Assert.Null(anchor.Recent());
        now = 10_000;
        Assert.Null(anchor.Recent());
        return Task.CompletedTask;
    }, CancellationToken.None);

    [Fact]
    public Task Without_a_recent_anchor_the_prompt_opens_as_a_dialog() => Session.Dispatch(async () =>
    {
        var dialogs = new Dialogs();
        var popovers = new PopoverService(dialogs, new PromptAnchor(() => 0), new TextCatalog(UiLanguage.English));

        var answer = await popovers.ShowAsync<string>(new TextBlock(), new DialogOptions { TitleKey = "zoom.title" });

        Assert.Equal("dialog", answer);
        Assert.Equal("zoom.title", dialogs.Title);
    }, CancellationToken.None);

    private sealed class Dialogs : IDialogService
    {
        public string? Title { get; private set; }

        public bool IsDialogOpen => false;

        public Task<TResult?> ShowAsync<TResult>(Control content, DialogOptions options, CancellationToken ct = default)
        {
            Title = options.TitleKey;
            return Task.FromResult((TResult?)(object)"dialog");
        }

        public Task ShowAsync(Control content, DialogOptions options, CancellationToken ct = default) => Task.CompletedTask;

        public void Close(object? result)
        {
        }
    }
}
