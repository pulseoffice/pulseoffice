using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PulseOffice.Foundation.Modules;
using PulseOffice.Settings;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Shell;
using PulseOffice.Testing;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Ribbon;
using PulseOffice.UI.Theming;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class InterfaceDensityTests(SharedExchangeSuite shared) : IClassFixture<SharedExchangeSuite>
{
    [Fact]
    public Task A_new_density_reaches_every_window_live_and_leaves_documents_alone() => InTwoWindows(Change);

    [Fact]
    public Task A_window_closed_after_a_change_of_density_is_released() => InTwoWindows((suite, primary, torn) =>
    {
        suite.Service<IDensityService>().Apply(InterfaceDensity.Comfortable);
        Settle(primary, torn);
    });

    private Task InTwoWindows(Action<ExchangeSuite, ShellWindow, ShellWindow> act) => shared.Dispatch(async () =>
    {
        var suite = await shared.Renewed(ModuleKind.Sheets, ModuleKind.Presentations);
        try
        {
            var released = TearOffAndReturn(suite, act);
            for (var pass = 0; pass < 3 && released.IsAlive; pass++)
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
                Dispatcher.UIThread.RunJobs();
            }
            Assert.False(released.IsAlive, "the closed window is still referenced");
        }
        finally
        {
            CloseAll(suite);
        }
    }, CancellationToken.None);

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference TearOffAndReturn(ExchangeSuite suite, Action<ExchangeSuite, ShellWindow, ShellWindow> act)
    {
        var host = suite.Service<IShellWindowHost>();
        var primary = Assert.IsType<ShellWindow>(host.Primary);
        var deck = suite.Document(ModuleKind.Presentations);
        var torn = Assert.IsType<ShellWindow>(host.TearOff(deck, new PixelPoint(60, 60)));
        act(suite, primary, torn);
        Assert.True(host.MoveTo(deck, primary, -1));
        Settle(primary);
        return new WeakReference(torn);
    }

    private static void Change(ExchangeSuite suite, ShellWindow primary, ShellWindow torn)
    {
        var density = suite.Service<IDensityService>();
        primary.Activate();
        var ledger = suite.Ledger;
        ledger.Workbook!.Sheets[0].SetValue(new CellAddress(2, 1), PulseOffice.Sheets.Values.CellValue.Text("kept"));
        var document = suite.Document(ModuleKind.Sheets);
        var view = document.View;
        var point = document.History.StatePoint;
        view.GetVisualDescendants().OfType<PulseOffice.Sheets.UI.SheetGridView>().Single().Refresh();
        primary.CaptureRenderedFrame()?.Dispose();
        Settle(primary, torn);
        var before = Outline(primary);

        density.Apply(InterfaceDensity.Touch);
        Settle(primary, torn);

        foreach (var window in new[] { primary, torn })
        {
            var strays = window.GetVisualDescendants().OfType<Control>()
                .Where(control => InterfaceMetrics.GetCurrent(control) != density.Metrics)
                .Select(control => control.GetType().Name + " in " + control.GetVisualParent()?.GetType().Name).Distinct().ToList();
            Assert.True(strays.Count == 0, string.Join(", ", strays));
            Assert.Equal(48, window.GetVisualDescendants().OfType<TitleBar>().Single().Bounds.Height);
            Assert.Equal(32, window.GetVisualDescendants().OfType<StatusBarView>().Single().Bounds.Height);
        }
        Assert.Same(view, document.View);
        Assert.Equal(point, document.History.StatePoint);
        Assert.Equal("kept", suite.Sheet.GetValue(new CellAddress(2, 1)).AsText());

        density.Apply(InterfaceDensity.Compact);
        Settle(primary, torn);
        var after = Outline(primary);
        Assert.True(before.SequenceEqual(after), string.Join("; ", before.Zip(after).Where(pair => pair.First != pair.Second).Take(8)));
    }

    private static IReadOnlyList<string> Outline(Window window) =>
        [.. window.GetVisualDescendants().OfType<Control>().Where(control => control.IsEffectivelyVisible)
            .Select(control => $"{Chain(control)} {control.Bounds} {(control as TextBlock)?.Text}")];

    private static string Chain(Control control) =>
        string.Join("<", new[] { control }.Concat(control.GetVisualAncestors().OfType<Control>().Take(4)).Select(part => part.GetType().Name));

    private static void CloseAll(ExchangeSuite suite)
    {
        foreach (var workspace in suite.Service<IWorkspaceSet>().Workspaces.Reverse().ToList())
            foreach (var document in workspace.Documents.ToList()) workspace.Close(document);
        suite.Service<IDensityService>().Apply(InterfaceDensity.Compact);
        Dispatcher.UIThread.RunJobs();
    }

    private static void Settle(params Window[] windows)
    {
        Dispatcher.UIThread.RunJobs();
        foreach (var window in windows) window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
    }
}

[Collection(HeadlessDesktopCollection.Name)]
public sealed class RibbonDensityTests(SharedExchangeSuite shared) : IClassFixture<SharedExchangeSuite>
{
    [Theory]
    [InlineData(InterfaceDensity.Compact, ModuleKind.Documents)]
    [InlineData(InterfaceDensity.Compact, ModuleKind.Sheets)]
    [InlineData(InterfaceDensity.Compact, ModuleKind.Presentations)]
    [InlineData(InterfaceDensity.Comfortable, ModuleKind.Documents)]
    [InlineData(InterfaceDensity.Comfortable, ModuleKind.Sheets)]
    [InlineData(InterfaceDensity.Comfortable, ModuleKind.Presentations)]
    [InlineData(InterfaceDensity.Touch, ModuleKind.Documents)]
    [InlineData(InterfaceDensity.Touch, ModuleKind.Sheets)]
    [InlineData(InterfaceDensity.Touch, ModuleKind.Presentations)]
    public Task No_ribbon_tab_is_clipped_at_1280_pixels_in_any_density(InterfaceDensity level, ModuleKind module) => shared.Dispatch(async () =>
    {
        var suite = await shared.Renewed(module);
        var density = suite.Service<IDensityService>();
        try
        {
            suite.Window.Width = 1280;
            density.Apply(level);
            suite.Activate(module);
            Settle(suite.Window);
            var strip = suite.Window.GetVisualDescendants().OfType<RibbonTabStrip>().Single();
            for (var tab = 0; tab < strip.Tabs.Count; tab++)
            {
                strip.Choose(tab);
                Settle(suite.Window);
                var where = $"{level} {module} {strip.Tabs[tab].Title}";
                Assert.True(strip.BoundsOf(tab)!.Value.Right <= strip.Bounds.Width + 0.5, where + ": tab");
                var groups = suite.Window.GetVisualDescendants().OfType<RibbonGroupsPanel>().Single();
                var last = groups.Children[^1];
                Assert.True(last.Bounds.Right <= groups.Bounds.Width + 0.5, $"{where}: {last.Bounds.Right} of {groups.Bounds.Width}");
            }
        }
        finally
        {
            density.Apply(InterfaceDensity.Compact);
            Dispatcher.UIThread.RunJobs();
        }
    }, CancellationToken.None);

    private static void Settle(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
    }
}
