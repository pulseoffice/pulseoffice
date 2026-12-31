using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PulseOffice.Localization;
using PulseOffice.Testing;
using PulseOffice.UI.Controls.Accessibility;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Panels;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Shortcuts;
using PulseOffice.UI.Controls.Tabs;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class Round385AccessibilityTests
{
    private static readonly TextCatalog Italian = new(UiLanguage.Italian);

    [Fact]
    public Task A_button_whose_content_is_a_panel_is_named_after_its_text() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var button = new Button { Content = new StackPanel { Children = { new Border(), new TextBlock { Text = "Apri un file" } } } };

        new ContentAutomationNames().Name(button);

        Assert.Equal("Apri un file", ControlAutomationPeer.CreatePeerForElement(button).GetName());
        return Task.CompletedTask;
    }, CancellationToken.None);

    [Fact]
    public Task A_list_row_and_a_list_of_the_side_panel_are_named_after_what_they_show() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var names = new ContentAutomationNames();
        using var attached = names.Attach();
        var list = new ListBox { ItemsSource = new Control[] { new StackPanel { Children = { new TextBlock { Text = "Titolo" }, new TextBlock { Text = "Stile" } } } } };
        var panel = new SidePanelView(Italian);
        panel.Register(new SidePanelPage("styles", () => list));
        var window = new Window { Width = 400, Height = 300, Content = panel };
        window.Show();
        panel.Show("styles");
        Dispatcher.UIThread.RunJobs();

        Assert.Equal("Titolo, Stile", ControlAutomationPeer.CreatePeerForElement(list.ContainerFromIndex(0)!).GetName());
        Assert.Equal(Italian["panel.styles.title"], AutomationProperties.GetName(list));
        Assert.Equal((Italian["panel.styles.title"], AutomationControlType.Pane),
            (ControlAutomationPeer.CreatePeerForElement(panel).GetName(), ControlAutomationPeer.CreatePeerForElement(panel).GetAutomationControlType()));
        window.Close();
        return Task.CompletedTask;
    }, CancellationToken.None);

    [Fact]
    public void A_colour_swatch_without_content_is_named_after_its_tip()
    {
        var swatch = new Button();
        ToolTip.SetTip(swatch, "#F97316");
        new ContentAutomationNames().Name(swatch);
        Assert.Equal("#F97316", AutomationProperties.GetName(swatch));
    }

    [Fact]
    public Task Horizontal_scroll_bar_buttons_and_the_bar_itself_speak_the_interface_language() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var bar = new ScrollBar { Orientation = Avalonia.Layout.Orientation.Horizontal, Width = 200, Maximum = 100, ViewportSize = 10 };
        var window = new Window { Width = 300, Height = 100, Content = bar };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        new ScrollBarAutomationNames(Italian).Name(bar);

        var named = bar.GetVisualDescendants().OfType<Control>().Select(AutomationProperties.GetName).ToList();
        Assert.DoesNotContain("Column left", named);
        Assert.DoesNotContain("Column right", named);
        Assert.Equal(Italian["scrollBar.horizontal"], AutomationProperties.GetName(bar));
        window.Close();
        return Task.CompletedTask;
    }, CancellationToken.None);

    [Fact]
    public Task Slider_parts_are_named() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var slider = new Slider { Width = 200, Maximum = 100, Value = 50 };
        var window = new Window { Width = 300, Height = 100, Content = slider };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        new ScrollBarAutomationNames(Italian).Name(slider);

        Assert.All(slider.GetVisualDescendants().OfType<Control>().Where(part => part is RepeatButton or Thumb),
            part => Assert.False(string.IsNullOrEmpty(AutomationProperties.GetName(part))));
        window.Close();
        return Task.CompletedTask;
    }, CancellationToken.None);

    [Fact]
    public Task The_font_picker_is_a_named_combo_box_with_its_family_as_value() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var picker = new TestFontPickers(Italian, new DialogHost()).Factory.Create("Calibri");

        var peer = ControlAutomationPeer.CreatePeerForElement(picker);

        Assert.Equal(AutomationControlType.ComboBox, peer.GetAutomationControlType());
        Assert.False(string.IsNullOrEmpty(peer.GetName()));
        Assert.Equal("Calibri", Assert.IsAssignableFrom<IValueProvider>(peer).Value);
        Assert.IsAssignableFrom<IExpandCollapseProvider>(peer);
        return Task.CompletedTask;
    }, CancellationToken.None);

    [Fact]
    public Task A_tab_strip_is_never_named_after_its_selected_tab() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var strip = new PageTabStrip(["Foglio1", "Foglio2"]);

        Assert.NotEqual("Foglio1", AutomationProperties.GetName(strip));
        strip.ListName = Italian["a11y.sheetTabs"];
        Assert.Equal(Italian["a11y.sheetTabs"], AutomationProperties.GetName(strip));
        return Task.CompletedTask;
    }, CancellationToken.None);

    [Theory]
    [InlineData(KeyModifiers.Alt, false, true)]
    [InlineData(KeyModifiers.Alt, true, false)]
    [InlineData(KeyModifiers.Control | KeyModifiers.Alt, false, false)]
    [InlineData(KeyModifiers.Control, true, true)]
    [InlineData(KeyModifiers.Shift, false, false)]
    public void Alt_with_a_letter_is_a_chord_unless_option_composes_text(KeyModifiers modifiers, bool optionComposes, bool chord) =>
        Assert.Equal(chord, TypingChordGuard.IsChord(modifiers, optionComposes));

    [Fact]
    public Task Shift_F10_opens_the_context_menu_attached_to_the_focused_control() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var button = new Button();
        var requested = false;
        button.ContextRequested += (_, e) =>
        {
            requested = true;
            e.Handled = true;
        };
        var key = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.F10, KeyModifiers = KeyModifiers.Shift, Source = button };

        Assert.True(new ContextMenuKeyRouting(new ContextMenuKey()).Route(key));
        Assert.True(requested);
        return Task.CompletedTask;
    }, CancellationToken.None);

    [Fact]
    public Task A_filmstrip_slot_reports_whether_it_is_selected() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var choice = new Choice();
        var slot = new ViewportLazySlot(() => new Border(), _ => 10) { Selection = choice };

        var peer = Assert.IsAssignableFrom<ISelectionItemProvider>(ControlAutomationPeer.CreatePeerForElement(slot));

        Assert.False(peer.IsSelected);
        peer.Select();
        Assert.True(peer.IsSelected);
        return Task.CompletedTask;
    }, CancellationToken.None);

    [Fact]
    public Task The_document_surface_exposes_no_template_children() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var box = new TextBox();
        var peer = new AccessibleSurfacePeer(box, new Surface());

        Assert.Empty(peer.GetChildren());
        return Task.CompletedTask;
    }, CancellationToken.None);

    [Fact]
    public void A_toast_does_not_expire_while_a_modal_covers_it()
    {
        var start = new DateTimeOffset(2026, 12, 23, 9, 0, 0, TimeSpan.Zero);
        var queue = new NotificationQueue(NotificationPolicy.Standard);
        queue.Cover(true, start);
        var entry = queue.Post(new Notification("closed unexpectedly", NotificationSeverity.Warning), start).Entry;

        Assert.Empty(queue.Expire(start.AddMinutes(5)));
        queue.Cover(false, start.AddMinutes(5));
        Assert.Equal(start.AddMinutes(5) + NotificationPolicy.Standard.LifetimeOf(NotificationSeverity.Warning), entry.Expires);
    }

    private sealed class Choice : IAccessibleSelectable
    {
        public bool IsSelected { get; private set; }

        public void Select() => IsSelected = true;
    }

    private sealed class Surface : IAccessibleSurface
    {
        public AutomationControlType AccessibleRole => AutomationControlType.Edit;

        public string AccessibleValue => string.Empty;

        public event EventHandler? AccessibleValueChanged { add { } remove { } }
    }
}
