using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PulseOffice.Document.Commands;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Accessibility;
using PulseOffice.UI.Controls.Exchange;
using PulseOffice.UI.Controls.Fields;
using PulseOffice.UI.Controls.Formatting;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class Round389AccessibilityAndPasteTests
{
    private static readonly TextCatalog English = new(UiLanguage.English);

    private sealed class FixedHistory(UndoStack history) : IPasteHistorySource
    {
        public UndoStack? Current => history;
    }

    [Fact]
    public Task A_composed_tabbed_dialog_exposes_only_its_selected_page_and_no_type_names() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var names = new StepButtonAutomationNames(English);
        var hidden = new TextBlock { Text = "Hidden page text" };
        var dialog = new TabbedDialogView(
            [
                new DialogTab("One", () => new StackPanel { Children = { new NumberBox(new NumberEntry(new NumericBounds(0, 10), true, System.Globalization.CultureInfo.InvariantCulture), 1, new MeasureUnits().Caption("pt")) } }),
                new DialogTab("Two", () => hidden),
            ], () => null, English);
        var window = new Window { Width = 400, Height = 300, Content = dialog };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        foreach (var button in dialog.GetVisualDescendants().OfType<Button>()) names.Name(button);

        var spoken = new List<(Control Owner, string? Name)>();
        Walk(ControlAutomationPeer.CreatePeerForElement(dialog), spoken);

        Assert.DoesNotContain(spoken, entry => entry.Name is { } name && name.StartsWith("PulseOffice.", StringComparison.Ordinal));
        Assert.DoesNotContain(spoken, entry => ReferenceEquals(entry.Owner, hidden));
        Assert.Contains(spoken, entry => entry.Name == English["measure.increase"]);
        window.Close();
        return Task.CompletedTask;
    }, CancellationToken.None);

    private static void Walk(AutomationPeer peer, List<(Control, string?)> spoken)
    {
        foreach (var child in peer.GetChildren())
        {
            if (child is ControlAutomationPeer control) spoken.Add((control.Owner, child.GetName()));
            Walk(child, spoken);
        }
    }

    [Fact]
    public Task A_slider_first_loaded_hidden_gets_its_parts_named_when_its_template_applies() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        using var attached = new ScrollBarAutomationNames(new TextCatalog(UiLanguage.Italian)).Attach();
        var slider = new Slider { Width = 200, Maximum = 100, IsVisible = false };
        var window = new Window { Width = 300, Height = 100, Content = slider };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        slider.IsVisible = true;
        Dispatcher.UIThread.RunJobs();

        var parts = slider.GetVisualDescendants().Where(part => part is Thumb or RepeatButton).Cast<Control>().ToList();
        Assert.NotEmpty(parts);
        Assert.All(parts, part => Assert.False(string.IsNullOrEmpty(AutomationProperties.GetName(part))));
        window.Close();
        return Task.CompletedTask;
    }, CancellationToken.None);

    [Fact]
    public Task An_icon_never_speaks_its_type_name() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var button = new Button { Content = new IconView(PulseOffice.UI.Icons.InterfaceGlyphs.ChevronUp, 9) };
        Assert.DoesNotContain("PulseOffice", ControlAutomationPeer.CreatePeerForElement(button).GetName() ?? string.Empty, StringComparison.Ordinal);
        return Task.CompletedTask;
    }, CancellationToken.None);

    [Fact]
    public Task The_paste_options_button_moves_without_touching_the_layout_and_stays_put() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var history = new UndoStack();
        history.Push(new DelegateAction("paste", () => { }, () => { }));
        var offer = new PasteOptionsOffer(new FixedHistory(history));
        var host = new Border { Width = 600, Height = 400 };
        var button = new PasteOptionsButton(offer, English, null);
        var area = new Panel { Children = { host, button } };
        var window = new Window { Width = 600, Height = 400, Content = area };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var desired = area.DesiredSize;

        offer.Offer([new PasteOption("A", string.Empty, () => true), new PasteOption("B", string.Empty, () => true)], 0, new ObjectPlace(host, new Rect(300, 200, 1, 16)));
        button.Follow();
        Dispatcher.UIThread.RunJobs();
        var first = button.Spot;
        var transform = button.RenderTransform;
        button.Follow();
        Dispatcher.UIThread.RunJobs();

        Assert.NotNull(first);
        Assert.Equal(first, button.Spot);
        Assert.Same(transform, button.RenderTransform);
        Assert.Equal(default, button.Margin);
        Assert.Equal(desired, area.DesiredSize);
        window.Close();
        return Task.CompletedTask;
    }, CancellationToken.None);
}
