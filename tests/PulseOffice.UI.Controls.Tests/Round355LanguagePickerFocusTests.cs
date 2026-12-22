using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Spelling;
using PulseOffice.UI.Icons;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class Round355LanguagePickerFocusTests
{
    [Fact]
    public Task The_language_picker_takes_the_keyboard_and_escape_cancels_it() => MacroEventsViewTests.Session.Dispatch(async () =>
    {
        var texts = new TextCatalog(UiLanguage.Italian);
        var panel = new SidePanelView(texts);
        var session = new TextReviewSession(panel);
        panel.Register(new SidePanelPage(TextReviewSession.PageKey, () => new TextReviewPanel(session, texts, new IconCatalog())));
        var window = new Window { Content = panel, Width = 360, Height = 600 };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var choices = new DictionaryLanguageNames(new InterfaceLanguageNames(new TextCatalog(UiLanguage.English)));

        var asked = session.AskAsync([choices.For("de-DE"), choices.For("it-IT")], 1, "command.folio.language.paragraph.title", CancellationToken.None);
        Dispatcher.UIThread.RunJobs();
        var view = Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(window).OfType<TextReviewPanel>().Single();
        Assert.True(view.LanguageSearch!.IsKeyboardFocusWithin);

        window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);

        Assert.Null(await asked);
        window.Close();
    }, CancellationToken.None);
}
