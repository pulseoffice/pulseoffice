using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Threading;
using PulseOffice.Document.Commands;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Accessibility;
using PulseOffice.UI.Controls.Exchange;
using PulseOffice.UI.Controls.LiveLanguage;
using PulseOffice.UI.Controls.Notifications;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class Round414LiveLanguageTests
{
    private sealed class FixedHistory(UndoStack history) : IPasteHistorySource
    {
        public UndoStack? Current => history;
    }

    [Fact]
    public Task Names_given_through_live_texts_follow_a_language_change_while_shown() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var texts = new TextCatalog(UiLanguage.Italian);
        var button = new PasteOptionsButton(new PasteOptionsOffer(new FixedHistory(new UndoStack())), texts, null);
        var bar = new Avalonia.Controls.Primitives.ScrollBar { Orientation = Avalonia.Layout.Orientation.Vertical, Height = 120, Maximum = 100, ViewportSize = 10 };
        var window = new Window { Width = 200, Height = 200, Content = new StackPanel { Children = { button, bar } } };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        new ScrollBarAutomationNames(texts).Name(bar);

        texts.Use(UiLanguage.French);

        Assert.Equal(texts["pasteOptions.button"], AutomationProperties.GetName(button));
        Assert.Equal(texts["pasteOptions.button"], ToolTip.GetTip(button));
        Assert.Equal(texts["scrollBar.vertical"], AutomationProperties.GetName(bar));
        Assert.Contains(texts["scrollBar.pageUp"], Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(bar).OfType<Control>().Select(AutomationProperties.GetName));
        window.Close();
        return Task.CompletedTask;
    }, CancellationToken.None);

    [Fact]
    public Task A_detached_control_catches_up_with_the_language_when_shown_again() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var texts = new TextCatalog(UiLanguage.Italian);
        var label = new Border();
        new LiveTexts(texts).Name(label, catalog => catalog["ruler.horizontal"]);

        texts.Use(UiLanguage.German);
        var window = new Window { Width = 100, Height = 100, Content = label };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(texts["ruler.horizontal"], AutomationProperties.GetName(label));
        window.Close();
        return Task.CompletedTask;
    }, CancellationToken.None);

    [Fact]
    public void Notification_history_entries_are_shown_in_the_current_language()
    {
        var texts = new TextCatalog(UiLanguage.Italian);
        var translation = new NotificationTranslation(texts);
        var plain = new NotificationRecord(new Notification(texts["status.readOnly"], NotificationSeverity.Error), DateTimeOffset.UnixEpoch, Language: UiLanguage.Italian);
        var formatted = new NotificationRecord(new Notification(texts.Format("find.foundInCell", "Foglio1.B7"), NotificationSeverity.Info), DateTimeOffset.UnixEpoch, Language: UiLanguage.Italian);

        texts.Use(UiLanguage.German);

        Assert.Equal(texts["status.readOnly"], translation.MessageOf(plain));
        Assert.Equal(texts.Format("find.foundInCell", "Foglio1.B7"), translation.MessageOf(formatted));
        Assert.Equal("Apri", new CallbackNotificationAction("notification.action.open", () => { }).LabelIn(new TextCatalog(UiLanguage.Italian)));
    }

    [Fact]
    public Task A_number_box_is_one_named_field_without_an_unknown_wrapper_or_presenter_panel() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var box = new NumberBox(new NumberEntry(new NumericBounds(0, 100, 1), true, System.Globalization.CultureInfo.InvariantCulture), 10);
        AutomationProperties.SetName(box, "Indent");
        var window = new Window { Width = 200, Height = 100, Content = box };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var peer = ControlAutomationPeer.CreatePeerForElement(box);

        Assert.NotEqual(AutomationControlType.Custom, peer.GetAutomationControlType());
        Assert.True(string.IsNullOrEmpty(peer.GetName()));
        Assert.DoesNotContain(peer.GetChildren(), child => child is ControlAutomationPeer { Owner: Avalonia.Controls.Presenters.ContentPresenter });
        window.Close();
        return Task.CompletedTask;
    }, CancellationToken.None);

    [Fact]
    public void A_singular_message_with_a_later_argument_is_translated_too()
    {
        var texts = new TextCatalog(UiLanguage.Italian);
        var posted = new NotificationRecord(new Notification(texts.Format("status.export.doneWithWarning", 1, "x9"), NotificationSeverity.Warning), DateTimeOffset.UnixEpoch, Language: UiLanguage.Italian);

        texts.Use(UiLanguage.German);

        Assert.Equal(texts.Format("status.export.doneWithWarning", 1, "x9"), new NotificationTranslation(texts).MessageOf(posted));
    }

    [Fact]
    public Task A_choice_group_and_a_section_are_named_groups_and_a_number_box_names_its_field() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var choices = new PulseOffice.UI.Controls.Choices.IconChoiceGroup([new("a", string.Empty, "Links"), new("b", string.Empty, "Rechts")], null, "Ausrichtung");
        var section = new PulseOffice.UI.Controls.Dialogs.DialogSection("Abstand");
        var number = new NumberBox(new NumberEntry(new NumericBounds(0, 9, 1), true, System.Globalization.CultureInfo.InvariantCulture), 1);
        AutomationProperties.SetName(number, "Einzug");
        var window = new Window { Width = 300, Height = 200, Content = new StackPanel { Children = { choices, section, number } } };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        foreach (var (control, name) in new (Control, string)[] { (choices, "Ausrichtung"), (section, "Abstand") })
        {
            var peer = ControlAutomationPeer.CreatePeerForElement(control);
            Assert.Equal((AutomationControlType.Group, name, true), (peer.GetAutomationControlType(), peer.GetName(), peer.IsControlElement()));
        }
        var box = Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(number).OfType<TextBox>().Single();
        Assert.Equal("Einzug", ControlAutomationPeer.CreatePeerForElement(box).GetName());
        window.Close();
        return Task.CompletedTask;
    }, CancellationToken.None);

    [Fact]
    public Task A_field_read_before_its_content_is_presented_shows_it_afterwards() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var box = new NumberBox(new NumberEntry(new NumericBounds(0, 100, 1), true, System.Globalization.CultureInfo.InvariantCulture), 10);
        var peer = ControlAutomationPeer.CreatePeerForElement(box);
        _ = peer.GetChildren();
        var window = new Window { Width = 200, Height = 100, Content = box };
        box.ApplyTemplate();
        _ = peer.GetChildren();

        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.NotEmpty(peer.GetChildren());
        window.Close();
        return Task.CompletedTask;
    }, CancellationToken.None);
}
