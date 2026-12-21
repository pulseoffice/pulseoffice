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

    [Fact]
    public void A_title_taken_from_a_menu_command_drops_its_ellipsis()
    {
        var options = new DialogOptions { TitleKey = "command.ledger.sheet.insertRows.title" };

        Assert.Equal("Inserisci righe", options.Headline(new TextCatalog(UiLanguage.Italian)));
    }

    [Fact]
    public Task Enter_confirms_a_popover_whose_proposed_text_is_selected() => Session.Dispatch(async () =>
    {
        var opener = new Button { Content = "Pivot" };
        var window = new Window { Width = 600, Height = 400, Content = opener };
        window.Show();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        var anchor = new PromptAnchor(() => 0);
        anchor.Note(opener);
        var popovers = new PopoverService(new Dialogs(), anchor, new TextCatalog(UiLanguage.English));
        var box = new TextBox { Text = "Pivot 1" };
        var confirmed = 0;
        var accept = new Button { Content = "OK", IsDefault = true };
        accept.Click += (_, _) => confirmed++;

        var shown = popovers.ShowAsync<string>(new StackPanel { Children = { box, accept } }, new DialogOptions { TitleKey = "zoom.title" });
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        Assert.True(box.IsFocused);
        Assert.Equal((0, 7), (box.SelectionStart, box.SelectionEnd));
        box.RaiseEvent(new Avalonia.Input.KeyEventArgs { RoutedEvent = Avalonia.Input.InputElement.KeyDownEvent, Key = Avalonia.Input.Key.Enter });

        Assert.Equal(1, confirmed);
        box.RaiseEvent(new Avalonia.Input.KeyEventArgs { RoutedEvent = Avalonia.Input.InputElement.KeyDownEvent, Key = Avalonia.Input.Key.Escape });
        Assert.Null(await shown);
        window.Close();
    }, CancellationToken.None);

    [Fact]
    public Task A_popover_wider_than_the_standard_flyout_is_not_clipped() => Session.Dispatch(async () =>
    {
        var opener = new Button { Content = "100 %", HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Bottom };
        var window = new Window { Width = 1200, Height = 800, Content = opener };
        window.Show();
        var anchor = new PromptAnchor(() => 0);
        anchor.Note(opener);
        var popovers = new PopoverService(new Dialogs(), anchor, new TextCatalog(UiLanguage.English));
        var content = new Border { Width = 600, Height = 40 };

        var shown = popovers.ShowAsync<string>(content, new DialogOptions { TitleKey = "zoom.title", PreferredWidth = 640 });
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        var presenter = Avalonia.VisualTree.VisualExtensions.FindAncestorOfType<FlyoutPresenter>(content);

        Assert.NotNull(presenter);
        Assert.True(presenter.Bounds.Width >= 600, $"presenter {presenter.Bounds.Width}");
        window.Close();
        Assert.Null(await shown);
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
