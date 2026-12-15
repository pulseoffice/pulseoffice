using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PulseOffice.Document.Forms;
using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using PulseOffice.Presentations;
using PulseOffice.Presentations.UI;
using PulseOffice.Testing;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Services;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class LinuxBatteryShowMessagesTests(HeadlessDesktopSession headless)
{
    private readonly UiThreadSession _session = headless.Session;

    [Fact]
    public Task Questions_and_warnings_of_a_show_appear_over_the_show() => _session.Dispatch(async () =>
    {
        await using var suite = await new ExchangeSuiteFactory().Open();
        suite.Activate(ModuleKind.Presentations);
        var deck = suite.Deck.Deck;
        suite.Deck.Actions.AddSlide(SlideLayout.Blank, 0);
        deck.Macros.Store(new DocumentMacro("Greet", MacroLanguage.JavaScript, "1"));
        var texts = suite.Service<ITextCatalog>();
        var macros = suite.Service<IDeckShowMacros>();
        var messages = suite.Service<IShowMessagesFactory>().Create();
        var renderer = new SlideRenderer(suite.Service<PulseOffice.UI.Controls.Shapes.IDrawingObjectRenderer>(), texts);
        var window = new PresentationWindow(deck, suite.Service<IAnimationScheduler>(), renderer,
            new PresentationOptions(0) { WithoutAnimation = true, Playlist = new ShowPlaylist().Main(deck), Texts = texts, Messages = messages });
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var slide = window.SlideNumber;

        var asking = messages.WhileAsync(() => macros.RunAsync(deck, "Greet", CancellationToken.None));
        Dispatcher.UIThread.RunJobs();

        var host = window.GetVisualDescendants().OfType<DialogHost>().Single();
        Assert.True(host.IsDialogOpen);
        Assert.Equal(texts["macro.consent.title"], host.TopDialogTitle);

        window.KeyPress(Key.Right, RawInputModifiers.None, PhysicalKey.ArrowRight, null);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(slide, window.SlideNumber);

        host.Close(null);
        await asking;
        Dispatcher.UIThread.RunJobs();
        await messages.WhileAsync(() => macros.RunAsync(deck, "Gone", CancellationToken.None));
        await messages.WhileAsync(() =>
        {
            suite.Service<IStatusBarService>().Report("saved", NotificationSeverity.Success);
            return Task.CompletedTask;
        });
        Dispatcher.UIThread.RunJobs();

        var shown = window.GetVisualDescendants().OfType<NotificationToastHost>().Single().Toasts
            .SelectMany(toast => toast.GetVisualDescendants().OfType<TextBlock>()).Select(text => text.Text).ToList();
        Assert.Contains(texts.Format("deck.show.macroMissing", "Gone"), shown);
        Assert.DoesNotContain("saved", shown);

        var open = suite.Service<IDialogService>();
        window.Close();
        Assert.False(open.IsDialogOpen);
    }, CancellationToken.None);
}
