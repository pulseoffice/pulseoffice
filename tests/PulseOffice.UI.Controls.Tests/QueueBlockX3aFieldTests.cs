using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Forms;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class QueueBlockX3aFieldTests
{
    [Fact]
    public Task DescribedChoicesKeepTheIndexAndCarryTheirSecondLine() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var form = new FormPromptView(string.Empty,
            [new ChoiceField("mode", "Mode", ["Plain", "Rich"], 1) { Descriptions = ["Only text", "With formatting"] }],
            new TextCatalog(UiLanguage.English));
        var window = new Window { Content = form };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var combo = form.GetVisualDescendants().OfType<ComboBox>().Single();
        Assert.Equal(new DescribedChoice("Rich", "With formatting"), combo.SelectedItem);
        Assert.NotNull(combo.SelectionBoxItemTemplate);
        Assert.Equal(1, form.Values["mode"]);
        window.Close();
    }, CancellationToken.None);

    [Fact]
    public Task TheDatePickerShowsOnlyForTheDateKind() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var editor = new CustomPropertiesEditor(new TextCatalog(UiLanguage.English), PulseOffice.UI.Theming.DesignTokens.For(PulseOffice.UI.Theming.InterfaceDensity.Compact),
            [new("When", "2026-01-02", 1), new("Note", "x", 0)], ["Text", "Date"], dateKind: 1, culture: System.Globalization.CultureInfo.InvariantCulture);
        var window = new Window { Content = editor };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var pickers = editor.GetVisualDescendants().OfType<Button>().Where(button => button.Flyout is not null).ToList();
        Assert.Equal(2, pickers.Count);
        Assert.Equal([true, false], pickers.Select(button => button.IsVisible));
        window.Close();
    }, CancellationToken.None);

    [Fact]
    public Task TheZoomSliderPutsOneHundredInTheMiddleAndStepsByTen() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var slider = new PulseOffice.UI.Controls.Zoom.StatusZoomSlider(new TextCatalog(UiLanguage.English), PulseOffice.UI.Theming.DesignTokens.For(PulseOffice.UI.Theming.InterfaceDensity.Compact));
        var asked = new List<double>();
        slider.ZoomRequested += (_, percent) => asked.Add(percent);
        slider.Show(105, 10, 400);

        Assert.Equal(0.5, slider.PositionOf(100), 6);
        Assert.Equal(400, slider.PercentAt(1), 6);
        Assert.Equal(10, slider.PercentAt(0), 6);
        slider.StepBy(-10);
        slider.StepBy(10);
        Assert.Equal([100d, 110d], asked);
    }, CancellationToken.None);

    [Fact]
    public Task StatusSegmentOptionsBecomeACheckedContextMenu() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var status = new PulseOffice.UI.Controls.Services.StatusBarService(TimeProvider.System, new PulseOffice.UI.Controls.Notifications.NotificationCenter(TimeProvider.System), new PulseOffice.UI.Controls.Notifications.NotificationHistory(TimeProvider.System));
        var segment = status.Register("totals", PulseOffice.UI.Controls.Services.StatusSegmentKind.Contextual);
        segment.Text = "Sum: 3";
        var on = false;
        segment.Options = [new PulseOffice.UI.Controls.Services.StatusSegmentOption("Sum", () => on, () => on = !on)];
        var bar = new StatusBarView(status);
        bar.Refresh();

        var shown = bar.GetLogicalDescendants().OfType<TextBlock>().Single(text => text.Text == "Sum: 3");
        var item = Assert.IsType<MenuItem>(Assert.Single(shown.ContextMenu!.Items));
        item.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(MenuItem.ClickEvent));
        Assert.True(on);
        status.Dispose();
    }, CancellationToken.None);
}
