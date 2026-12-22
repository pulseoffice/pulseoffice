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

public sealed class RibbonTabsTests
{
    private static UiThreadSession Session => MacroEventsViewTests.Session;

    private sealed record Scene(Window Window, RibbonView Ribbon, RibbonTabStrip Tabs, List<string> Invoked);

    private static RibbonItem Item(string id, string title) =>
        new(new CommandDefinition { Id = new CommandId(id), Execute = (_, _) => Task.CompletedTask }, true, title, null);

    private static Scene Open()
    {
        var services = new RibbonServices(
            new IconCatalog(), new TextCatalog(UiLanguage.English), null, new RibbonStripLayout(), new RibbonReductionPlanner(),
            new RibbonSlotCatalog([new CommandSlotFactory()]));
        var ribbon = new RibbonView(services);
        var invoked = new List<string>();
        ribbon.CommandInvoked += (_, invocation) => invoked.Add(invocation.CommandId);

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
        return new Scene(window, ribbon, ribbon.GetVisualDescendants().OfType<RibbonTabStrip>().Single(), invoked);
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
}
