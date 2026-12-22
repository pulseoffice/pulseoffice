using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Document.Commands;
using PulseOffice.Foundation.Modules;
using PulseOffice.Shell;
using PulseOffice.Shell.Surfaces;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Theming;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public class MenuDrawerTests(HeadlessDesktopSession headless)
{
    private static T Fake<T>() where T : class => System.Reflection.DispatchProxy.Create<T, StaleMenuContextTests.Inert>();

    private sealed class Rig
    {
        public Rig()
        {
            Registry = new CommandRegistry(Fake<PulseOffice.Localization.ITextCatalog>());
            foreach (var (id, path, chosen) in new[] { ("test.open", "File/Open", (bool?)null), ("test.deep", "File/Export/Deep", null), ("test.grid", "View/Grid", true) })
                Registry.Register(new CommandDefinition
                {
                    Id = new CommandId(id),
                    Module = ModuleKind.Sheets,
                    MenuPath = path,
                    CheckedWhen = chosen is null ? null : _ => chosen.Value,
                    Execute = (_, _) =>
                    {
                        Ran.Add(id);
                        return Task.CompletedTask;
                    },
                });
            var executor = new CommandExecutor(
                Fake<IStatusBarService>(), Fake<PulseOffice.UI.Controls.Notifications.INotificationHistory>(),
                Registry, Fake<PulseOffice.Localization.ITextCatalog>(), Fake<ICommandRecorder>(), new CommandEffectChecks([]), Workspace,
                NullLogger<CommandExecutor>.Instance);
            Factory = new CommandSurfaceFactory(
                Registry, new RibbonProjection(Registry, Fake<IRibbonDisplayMap>()), executor, Workspace, new MenuPlanner(),
                Fake<PulseOffice.UI.Controls.Text.ITextEditingRouter>());
            Workspace.Open(new OpenDocument(ModuleKind.Sheets, "Conti", new Panel(), new UndoStack()));
        }

        public List<string> Ran { get; } = [];

        public CommandRegistry Registry { get; }

        public DocumentWorkspace Workspace { get; } = new();

        public CommandSurfaceFactory Factory { get; }

        public MenuDrawerView Drawer(Func<string, IReadOnlyList<CommandPaletteSection>>? search = null)
        {
            var view = new MenuDrawerView(Factory.MenuTree(Workspace.Context), search ?? (_ => []), Fake<PulseOffice.UI.Icons.IIconCatalog>(), Fake<PulseOffice.Localization.ITextCatalog>());
            new Window { Content = view, Width = 400, Height = 600 }.Show();
            Dispatcher.UIThread.RunJobs();
            return view;
        }
    }

    private static bool Named(Button row, string title) =>
        Avalonia.Automation.AutomationProperties.GetName(row) is { } name
        && (name == title || name.EndsWith("." + title, StringComparison.Ordinal) || name.Contains("." + title + ".", StringComparison.Ordinal));

    private static Button Row(MenuDrawerView drawer, string title) => drawer.VisibleRows.Single(row => Named(row, title));

    private static void Tap(Button row)
    {
        row.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
    }

    [Fact]
    public Task The_drawer_shows_the_same_menus_as_the_menu_bar() => headless.Session.Dispatch(() =>
    {
        var rig = new Rig();
        var bar = rig.Factory.BuildMenu(rig.Workspace.Context).Items.OfType<MenuItem>().Select(item => (string)item.Header!).ToList();
        var drawer = rig.Drawer();

        Assert.Equal(bar, drawer.VisibleRows.Select(row => Avalonia.Automation.AutomationProperties.GetName(row)!).ToList());
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task A_menu_expands_in_place_and_a_command_closes_the_drawer_with_it() => headless.Session.Dispatch(() =>
    {
        var rig = new Rig();
        var drawer = rig.Drawer();
        object? result = "open";
        drawer.Completed += (_, chosen) => result = chosen;

        Tap(Row(drawer, "File"));
        Assert.Contains(drawer.VisibleRows, row => Named(row, "test.open"));
        Tap(Row(drawer, "Export"));
        Tap(Row(drawer, "test.deep"));

        Assert.Equal("test.deep", Assert.IsType<CommandDefinition>(result).Id.Value);
        Assert.Empty(rig.Ran);
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task A_checked_command_carries_its_state() => headless.Session.Dispatch(() =>
    {
        var rig = new Rig();
        var drawer = rig.Drawer();
        Tap(Row(drawer, "View"));

        Assert.False(string.IsNullOrEmpty(Avalonia.Automation.AutomationProperties.GetItemStatus(Row(drawer, "test.grid"))));
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task The_keyboard_walks_expands_and_collapses_the_menus() => headless.Session.Dispatch(() =>
    {
        var rig = new Rig();
        var drawer = rig.Drawer();
        var window = (Window)drawer.Parent!;
        drawer.InitialFocus!.Focus();

        window.KeyPress(Key.Down, RawInputModifiers.None, PhysicalKey.ArrowDown, null);
        window.KeyPress(Key.Right, RawInputModifiers.None, PhysicalKey.ArrowRight, null);
        Dispatcher.UIThread.RunJobs();
        Assert.Contains(drawer.VisibleRows, row => Named(row, "test.open"));

        window.KeyPress(Key.Left, RawInputModifiers.None, PhysicalKey.ArrowLeft, null);
        Dispatcher.UIThread.RunJobs();
        Assert.DoesNotContain(drawer.VisibleRows, row => Named(row, "test.open"));
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task A_query_lists_the_palette_results_as_rows() => headless.Session.Dispatch(() =>
    {
        var rig = new Rig();
        var open = rig.Registry.Find(new CommandId("test.open"))!;
        var drawer = rig.Drawer(query => query == "op" ? [new CommandPaletteSection(null, [new CommandPresentation(open, "Open", null, "File", null)])] : []);

        drawer.Query = "op";
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(["Open"], drawer.VisibleRows.Select(row => Avalonia.Automation.AutomationProperties.GetName(row)).ToList());

        drawer.Query = "zz";
        Dispatcher.UIThread.RunJobs();
        Assert.True(drawer.ShowsNoMatches);
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task Round340_a_query_keeps_the_titles_of_the_palette_sections() => headless.Session.Dispatch(() =>
    {
        var rig = new Rig();
        var open = rig.Registry.Find(new CommandId("test.open"))!;
        var drawer = rig.Drawer(_ => [new CommandPaletteSection("Settings", [new CommandPresentation(open, "Open", null, "File", null)])]);

        drawer.Query = "op";
        Dispatcher.UIThread.RunJobs();
        Assert.Contains(Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(drawer).OfType<TextBlock>(),
            block => block.Classes.Contains("menuDrawerSection") && block.Text == "SETTINGS");
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task A_swipe_to_the_left_closes_the_drawer() => headless.Session.Dispatch(() =>
    {
        var rig = new Rig();
        var drawer = rig.Drawer();
        var window = (Window)drawer.Parent!;
        var closed = false;
        drawer.Completed += (_, chosen) => closed = chosen is null;

        window.MouseDown(new Avalonia.Point(300, 300), MouseButton.Left);
        window.MouseMove(new Avalonia.Point(200, 305));
        window.MouseUp(new Avalonia.Point(200, 305), MouseButton.Left);

        Assert.True(closed);
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task Touch_swaps_the_menu_bar_for_the_drawer_button_and_back() => headless.Session.Dispatch(async () =>
    {
        var rig = new Rig();
        var host = new StackPanel();
        var dialogs = new DialogHost { Content = host };
        var window = new Window { Content = dialogs, Width = 800, Height = 600 };
        window.Show();
        var menus = new TitleBarMenus(host, rig.Factory, dialogs, Fake<ICommandPaletteSource>(), Fake<PulseOffice.UI.Icons.IIconCatalog>(), Fake<PulseOffice.Localization.ITextCatalog>(), new InterfaceLock());
        menus.Show(rig.Workspace.Context);
        Assert.IsAssignableFrom<Menu>(Assert.Single(host.Children));

        InterfaceMetrics.SetCurrent(window, DesignTokens.For(InterfaceDensity.Touch));
        Assert.True(menus.ShowsDrawerButton);
        Assert.True(menus.DrawerButton.Width >= 40);

        var opening = menus.OpenDrawerAsync();
        Dispatcher.UIThread.RunJobs();
        Assert.True(dialogs.IsDialogOpen);
        Tap(Row(menus.OpenDrawer!, "File"));
        Tap(Row(menus.OpenDrawer!, "test.open"));
        await opening;
        Assert.False(dialogs.IsDialogOpen);
        Assert.Equal(["test.open"], rig.Ran);

        InterfaceMetrics.SetCurrent(window, DesignTokens.For(InterfaceDensity.Comfortable));
        Assert.IsAssignableFrom<Menu>(Assert.Single(host.Children));
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task The_drawer_does_not_open_over_a_modal_or_a_locked_interface() => headless.Session.Dispatch(async () =>
    {
        var rig = new Rig();
        var host = new StackPanel();
        var dialogs = new DialogHost { Content = host };
        new Window { Content = dialogs, Width = 800, Height = 600 }.Show();
        var interfaceLock = new InterfaceLock();
        var menus = new TitleBarMenus(host, rig.Factory, dialogs, Fake<ICommandPaletteSource>(), Fake<PulseOffice.UI.Icons.IIconCatalog>(), Fake<PulseOffice.Localization.ITextCatalog>(), interfaceLock);
        menus.Show(rig.Workspace.Context);

        using (interfaceLock.Acquire())
        {
            await menus.OpenDrawerAsync();
            Assert.False(dialogs.IsDialogOpen);
        }

        _ = dialogs.ShowAsync(new TextBlock(), new DialogOptions { TitleKey = "x" });
        await menus.OpenDrawerAsync();
        Assert.Null(menus.OpenDrawer);
        dialogs.Close(null);
    }, TestContext.Current.CancellationToken);
}
