using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using PulseOffice.Platform;
using PulseOffice.UI.Controls.Accessibility;
using PulseOffice.UI.Controls.Choices;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class SpokenInterfaceTests
{
    [Fact]
    public Task A_changed_name_is_told_unless_it_is_held() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        using var changes = new AutomationNameChanges(new FixedHostSystem(HostSystemKind.Linux)).Attach();
        var box = new Button();
        var told = Told(box, AutomationElementIdentifiers.NameProperty);

        AutomationProperties.SetName(box, "One");
        box.SetValue(AutomationNameChanges.HeldProperty, true);
        AutomationProperties.SetName(box, "Two");

        Assert.Equal(["One"], told);
        return Task.CompletedTask;
    }, CancellationToken.None);

    [Fact]
    public Task A_surface_whose_name_tells_its_value_tells_every_change() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var surface = new Surface { AccessibleValue = "Slide 1" };
        var owner = new Border();
        AutomationProperties.SetName(owner, "Editor");
        var peer = new AccessibleSurfacePeer(owner, surface);
        var told = new List<object?>();
        peer.PropertyChanged += (_, change) =>
        {
            if (change.Property == AutomationElementIdentifiers.NameProperty) told.Add(change.NewValue);
        };

        surface.Tell("Slide 2");

        Assert.Equal("Editor, Slide 2", peer.GetName());
        Assert.Equal(["Editor, Slide 2"], told);
        return Task.CompletedTask;
    }, CancellationToken.None);

    [Fact]
    public Task A_choice_button_tells_whether_it_is_chosen_only_when_it_is_a_choice() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var button = new ChoiceButton();
        var peer = ControlAutomationPeer.CreatePeerForElement(button);

        Assert.Null(peer.GetProvider<IToggleProvider>());
        button.MarkChosen(true);

        Assert.Equal(ToggleState.On, peer.GetProvider<IToggleProvider>()!.ToggleState);
        Assert.Contains("checked", button.Classes);
        return Task.CompletedTask;
    }, CancellationToken.None);

    [Fact]
    public Task Fields_take_the_text_beside_or_above_them_and_never_another_field() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var beside = new TextBox();
        var above = new ComboBox();
        var after = new TextBox();
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), Children = { new TextBlock { Text = "Beside" }, beside } };
        Grid.SetColumn(beside, 1);
        var window = new Window { Content = new StackPanel { Children = { row, new TextBlock { Text = "Above" }, new Border { Child = above }, after } } };
        window.Show();
        var labels = new FieldLabels();

        Assert.Equal("Beside", labels.LabelOf(beside)?.Text);
        Assert.Equal("Above", labels.LabelOf(above)?.Text);
        Assert.Null(labels.LabelOf(after));
        window.Close();
        return Task.CompletedTask;
    }, CancellationToken.None);

    [Theory]
    [InlineData(HostSystemKind.Linux, "Saved")]
    [InlineData(HostSystemKind.Windows, null)]
    public Task A_live_region_is_told_through_the_window_only_where_the_platform_does_not(HostSystemKind kind, string? expected) => MacroEventsViewTests.Session.Dispatch(() =>
    {
        using var announcements = new LiveAnnouncements(new FixedHostSystem(kind)).Attach();
        var region = new TextBlock();
        AutomationProperties.SetLiveSetting(region, AutomationLiveSetting.Polite);
        var window = new Window { Content = region };
        window.Show();

        region.Text = "Saved";
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(expected, AutomationProperties.GetHelpText(window));
        window.Close();
        return Task.CompletedTask;
    }, CancellationToken.None);

    [Fact]
    public Task The_entry_and_the_steps_of_a_number_field_are_named() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var field = new NumericUpDown();
        AutomationProperties.SetName(field, "Columns");
        var window = new Window { Content = field };
        window.Show();
        var names = new StepButtonAutomationNames(new PulseOffice.Localization.TextCatalog(PulseOffice.Localization.UiLanguage.English));

        names.Name(field);

        Assert.Equal("Columns", AutomationProperties.GetName(Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(field).OfType<TextBox>().First()));
        window.Close();
        return Task.CompletedTask;
    }, CancellationToken.None);

    private static List<object?> Told(Control control, AutomationProperty property)
    {
        var told = new List<object?>();
        ControlAutomationPeer.CreatePeerForElement(control).PropertyChanged += (_, change) =>
        {
            if (change.Property == property) told.Add(change.NewValue);
        };
        return told;
    }

    private sealed class Surface : IAccessibleSurface
    {
        public AutomationControlType AccessibleRole => AutomationControlType.Pane;

        public string AccessibleValue { get; set; } = string.Empty;

        public bool NameTellsValue => true;

        public event EventHandler? AccessibleValueChanged;

        public void Tell(string value)
        {
            AccessibleValue = value;
            AccessibleValueChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
