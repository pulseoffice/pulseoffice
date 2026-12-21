using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using PulseOffice.Testing;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Ribbon;
using PulseOffice.UI.Icons;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class RibbonCollapseTests
{
    private static UiThreadSession Session => MacroEventsViewTests.Session;

    private sealed record Scene(Window Window, RibbonView Ribbon, RibbonTabStrip Tabs, List<string> Invoked, List<string> Toggles);

    private static RibbonItem Item(string id, string title) =>
        new(new CommandDefinition { Id = new CommandId(id), Execute = (_, _) => Task.CompletedTask }, true, title, null);

    private static Scene Open()
    {
        var services = new RibbonServices(
            new IconCatalog(), new TextCatalog(UiLanguage.English), null, new RibbonStripLayout(), new RibbonReductionPlanner(),
            new RibbonSlotCatalog([new CommandSlotFactory()]));
        var ribbon = new RibbonView(services);
        var invoked = new List<string>();
        var toggles = new List<string>();
        ribbon.CommandInvoked += (_, invocation) => invoked.Add(invocation.CommandId);
        ribbon.CollapseToggleRequested += (_, _) => toggles.Add("toggle");

        var root = new DockPanel();
        DockPanel.SetDock(ribbon, Dock.Top);
        root.Children.Add(ribbon);
        root.Children.Add(new TextBox());
        var window = new Window { Width = 800, Height = 400, Content = root };
        window.Show();
        ribbon.Update(new RibbonModel(
        [
            new RibbonTab("Home", [new RibbonGroup("Clipboard", [Item("test.copy", "Copy")])]),
            new RibbonTab("Insert", [new RibbonGroup("Tables", [Item("test.table", "Table")])]),
        ]));
        Pump(window);
        return new Scene(window, ribbon, ribbon.GetVisualDescendants().OfType<RibbonTabStrip>().Single(), invoked, toggles);
    }

    private static void Pump(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
    }

    private static void Click(Scene scene, int tab)
    {
        var bounds = scene.Tabs.BoundsOf(tab)!.Value;
        var point = scene.Tabs.TranslatePoint(bounds.Center, scene.Window)!.Value;
        scene.Window.MouseDown(point, MouseButton.Left);
        scene.Window.MouseUp(point, MouseButton.Left);
        Pump(scene.Window);
    }

    [Fact]
    public Task A_tab_shown_only_because_the_loading_ribbon_lacked_home_gives_way_to_home() => Session.Dispatch(() =>
    {
        var scene = Open();
        var home = new RibbonTab("Home", [new RibbonGroup("Clipboard", [Item("test.copy", "Copy")])]);
        var view = new RibbonTab("View", [new RibbonGroup("Zoom", [Item("test.zoom", "Zoom")])]);

        scene.Ribbon.Update(new RibbonModel([view], ModuleKind.Sheets));
        scene.Ribbon.Update(new RibbonModel([home, view], ModuleKind.Sheets));
        Pump(scene.Window);
        Assert.Equal("Home", scene.Tabs.Current?.Title);

        Click(scene, 1);
        scene.Ribbon.Update(new RibbonModel([home, view, new RibbonTab("Chart", [])], ModuleKind.Sheets));
        Pump(scene.Window);
        Assert.Equal("View", scene.Tabs.Current?.Title);
        scene.Window.Close();
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task A_gallery_gives_up_columns_before_its_names_and_takes_them_back_when_the_window_grows() => Session.Dispatch(() =>
    {
        var services = new RibbonServices(
            new IconCatalog(), new TextCatalog(UiLanguage.English), null, new RibbonStripLayout(), new RibbonReductionPlanner(),
            new RibbonSlotCatalog([new BandGallerySlotFactory(new RibbonBandLayout(), new PulseOffice.UI.Theming.WcagColorContrast()), new CommandSlotFactory()]));
        var ribbon = new RibbonView(services);
        var choices = new ChoiceSpec(() => [.. Enumerable.Range(0, 9).Select(index => new RibbonChoice($"k{index}", $"Choice {index}"))], () => "k0")
        {
            Look = RibbonChoiceLook.Band,
            Band = new RibbonBandSpec(1, 8, 16.0 / 9.0),
        };
        var window = new Window { Width = 1400, Height = 300, Content = ribbon };
        window.Show();
        ribbon.Update(new RibbonModel([new RibbonTab("Home", [new RibbonGroup("Transition",
            [new RibbonItem(new CommandDefinition { Id = new CommandId("test.gallery"), Execute = (_, _) => Task.CompletedTask, RibbonControl = choices }, true, "Gallery", null)])])]));
        Pump(window);

        int Columns() => ribbon.GetVisualDescendants().OfType<RibbonBandPanel>().Single().Columns;

        Assert.Equal(8, Columns());
        window.Width = 600;
        Pump(window);
        Assert.InRange(Columns(), 3, 7);
        window.Width = 1400;
        Pump(window);
        Assert.Equal(8, Columns());
        window.Close();
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task A_collapsed_ribbon_shows_only_its_tabs_and_a_tab_opens_the_groups_until_a_command_runs() => Session.Dispatch(() =>
    {
        var scene = Open();
        var expanded = scene.Ribbon.Bounds.Height;

        scene.Ribbon.Collapsed = true;
        Pump(scene.Window);
        Assert.True(scene.Ribbon.Bounds.Height < expanded / 2);
        Assert.False(scene.Ribbon.OverlayOpen);

        Click(scene, 1);
        Assert.True(scene.Ribbon.OverlayOpen);

        scene.Window.KeyPress(Key.F10, RawInputModifiers.None, PhysicalKey.F10, null);
        scene.Window.KeyRelease(Key.F10, RawInputModifiers.None, PhysicalKey.F10, null);
        Pump(scene.Window);
        var tip = scene.Ribbon.KeyTips.TipOf("Home")!;
        foreach (var letter in tip)
        {
            scene.Window.KeyPress(Key.A + (letter - 'A'), RawInputModifiers.None, PhysicalKey.None, letter.ToString().ToLowerInvariant());
            scene.Window.KeyRelease(Key.A + (letter - 'A'), RawInputModifiers.None, PhysicalKey.None, letter.ToString().ToLowerInvariant());
            Pump(scene.Window);
        }
        Assert.True(scene.Ribbon.OverlayOpen);
        var copy = scene.Ribbon.KeyTips.TipOf("Copy")!;
        foreach (var letter in copy)
        {
            var key = letter is >= '0' and <= '9' ? Key.D0 + (letter - '0') : Key.A + (letter - 'A');
            scene.Window.KeyPress(key, RawInputModifiers.None, PhysicalKey.None, letter.ToString().ToLowerInvariant());
            scene.Window.KeyRelease(key, RawInputModifiers.None, PhysicalKey.None, letter.ToString().ToLowerInvariant());
            Pump(scene.Window);
        }
        Assert.Equal(new[] { "test.copy" }, scene.Invoked);
        Assert.False(scene.Ribbon.OverlayOpen);

        scene.Ribbon.Collapsed = false;
        Pump(scene.Window);
        Assert.Equal(expanded, scene.Ribbon.Bounds.Height);
        Click(scene, 0);
        Assert.False(scene.Ribbon.OverlayOpen);
        scene.Window.Close();
    }, CancellationToken.None);

    [Fact]
    public Task Double_clicking_a_tab_and_the_chevron_ask_to_toggle_the_collapse() => Session.Dispatch(() =>
    {
        var scene = Open();
        var bounds = scene.Tabs.BoundsOf(0)!.Value;
        var point = scene.Tabs.TranslatePoint(bounds.Center, scene.Window)!.Value;
        scene.Window.MouseDown(point, MouseButton.Left);
        scene.Window.MouseUp(point, MouseButton.Left);
        scene.Window.MouseDown(point, MouseButton.Left, RawInputModifiers.None);
        scene.Window.MouseUp(point, MouseButton.Left);
        Pump(scene.Window);
        Assert.Single(scene.Toggles);

        var chevron = scene.Ribbon.GetVisualDescendants().OfType<Button>().Single(button => button.Content is IconView);
        chevron.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        Assert.Equal(2, scene.Toggles.Count);
        scene.Window.Close();
    }, CancellationToken.None);

    [Fact]
    public Task A_double_click_on_a_tab_of_a_collapsed_ribbon_asks_to_expand_it() => Session.Dispatch(() =>
    {
        var scene = Open();
        scene.Ribbon.Collapsed = true;
        Pump(scene.Window);

        Click(scene, 1);
        Click(scene, 1);

        Assert.Equal(new[] { "toggle" }, scene.Toggles);
        scene.Window.Close();
    }, CancellationToken.None);

    [Fact]
    public Task A_press_outside_the_open_overlay_also_reaches_what_it_hits() => Session.Dispatch(() =>
    {
        var scene = Open();
        var pressed = 0;
        var target = new Button { Height = 40, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Bottom };
        target.Click += (_, _) => pressed++;
        var root = (DockPanel)scene.Window.Content!;
        root.Children.RemoveAt(1);
        root.Children.Add(target);
        scene.Ribbon.Collapsed = true;
        Pump(scene.Window);

        Click(scene, 0);
        Assert.True(scene.Ribbon.OverlayOpen);
        Click(scene, 0);
        Assert.False(scene.Ribbon.OverlayOpen);
        Click(scene, 1);
        Assert.True(scene.Ribbon.OverlayOpen);
        var point = target.TranslatePoint(new Point(20, 20), scene.Window)!.Value;
        scene.Window.MouseDown(point, MouseButton.Left);
        scene.Window.MouseUp(point, MouseButton.Left);
        Pump(scene.Window);
        Assert.False(scene.Ribbon.OverlayOpen);
        Assert.Equal(1, pressed);
        scene.Window.Close();
    }, TestContext.Current.CancellationToken);
}
