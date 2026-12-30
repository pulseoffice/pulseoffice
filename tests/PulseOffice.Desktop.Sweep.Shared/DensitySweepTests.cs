using System.Text;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Desktop.Composition;
using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using PulseOffice.Settings;
using PulseOffice.Shell;
using PulseOffice.Testing;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Ribbon;
using PulseOffice.UI.Controls.Settings;
using PulseOffice.UI.Controls.Tabs;
using PulseOffice.UI.Theming;
using Xunit;

namespace PulseOffice.Desktop.Tests;

internal sealed class DensityStage : IAsyncDisposable
{
    private static readonly Size Usual = Environment.GetEnvironmentVariable("PULSEOFFICE_DENSITY_WINDOW") is { Length: > 0 } size ? Size.Parse(size) : new Size(1280, 800);

    private readonly ServiceProvider _provider;
    private readonly string _module;
    private object? _point;

    public DensityStage(string module)
    {
        _module = module;
        _provider = new SweepHost().Register().BuildServiceProvider(ServiceConfiguration.ProviderOptions);
        Registry = new ShellComposition(_provider).Compose();
        _provider.GetRequiredService<IThemeService>().Apply(ThemePreference.Light);
        Palette.Apply(Application.Current!.Resources, PaletteVariant.Light);
        Window = _provider.GetRequiredService<ShellWindow>();
        Resize(Usual);
        Window.Show();
        Executor = _provider.GetRequiredService<CommandExecutor>();
        Workspace = _provider.GetRequiredService<IDocumentWorkspace>();
        Panel = _provider.GetRequiredService<ISidePanelHost>();
        Density = _provider.GetRequiredService<IDensityService>();
        Host = Window.GetVisualDescendants().OfType<DialogHost>().Single();
    }

    public CommandRegistry Registry { get; }

    public ShellWindow Window { get; }

    public CommandExecutor Executor { get; }

    public IDocumentWorkspace Workspace { get; }

    public ISidePanelHost Panel { get; }

    public IDensityService Density { get; }

    public DialogHost Host { get; }

    public ModuleKind Kind => _module switch { "sheets" => ModuleKind.Sheets, "documents" => ModuleKind.Documents, _ => ModuleKind.Presentations };

    public static bool RightToLeft => Environment.GetEnvironmentVariable("PULSEOFFICE_DENSITY_DIRECTION") == "rtl";

    public void Speak(UiLanguage language)
    {
        _provider.GetRequiredService<ITextCatalog>().Use(language);
        System.Globalization.CultureInfo.CurrentCulture = _provider.GetRequiredService<IInterfaceCulture>().Culture;
        _provider.GetRequiredService<IInterfaceDirection>().Use(RightToLeft ? "ar" : language.Tag);
        _provider.GetRequiredService<UI.Controls.Fonts.IInterfaceFontFallbacks>().Use(language.Tag);
        Settle();
        if (RightToLeft && !Window.IsMirrored()) throw new InvalidOperationException("the window is not mirrored");
    }

    public void Resize(Size size)
    {
        Window.Width = size.Width;
        Window.Height = size.Height;
        Settle();
    }

    public void Settle()
    {
        for (var pass = 0; pass < 2; pass++)
        {
            Dispatcher.UIThread.RunJobs();
            Window.UpdateLayout();
        }
        Dispatcher.UIThread.RunJobs();
    }

    public void Apply(InterfaceDensity density)
    {
        if (Density.Density != density) Density.Apply(density);
        Settle();
    }

    public async Task Prepare(IDensityContext context)
    {
        CloseSurfaces();
        var previous = Workspace.Documents.ToList();
        await Executor.ExecuteAsync(Registry.Find(new CommandId($"shell.file.new.{_module}"))!, Workspace.Context);
        Settle();
        foreach (var open in previous.Where(open => !ReferenceEquals(open, Workspace.Active))) Workspace.Close(open);
        ((UI.Controls.Services.IDocumentFocusTarget)Workspace.Active!.View).FocusDocument();
        Settle();
        foreach (var line in _module == "sheets" ? new[] { "Voce", "20", "30" } : _module == "documents" ? new[] { "Uno due tre" } : [])
        {
            Window.KeyTextInput(line);
            Window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            Dispatcher.UIThread.RunJobs();
        }
        if (_module == "sheets")
            for (var step = 0; step < 3; step++) Window.KeyPress(Key.Up, RawInputModifiers.None, PhysicalKey.ArrowUp, null);
        else if (_module == "documents")
        {
            Window.KeyPress(Key.Up, RawInputModifiers.None, PhysicalKey.ArrowUp, null);
            Window.KeyPress(Key.End, RawInputModifiers.Shift, PhysicalKey.End, null);
        }
        Settle();
        context.Arrange(new SweepStage(_provider, Window, Workspace));
        Settle();
        Window.UpdateForContext(Workspace.Context);
        Settle();
        _point = Workspace.Active!.History.StatePoint;
        _document = Workspace.Active;
        _selection = Workspace.Context.Selection;
    }

    private OpenDocument? _document;
    private SelectionKind _selection;

    public bool Restore()
    {
        CloseSurfaces();
        if (!ReferenceEquals(Workspace.Active, _document) || Workspace.Documents.Count != 1) return false;
        for (var step = 0; step < 8 && !ReferenceEquals(_document!.History.StatePoint, _point) && _document.History.CanUndo; step++) _document.History.Undo();
        Settle();
        return ReferenceEquals(_document!.History.StatePoint, _point) && Workspace.Context.Selection == _selection;
    }

    public void CloseSurfaces()
    {
        while (Host.IsDialogOpen)
        {
            Host.Close(null);
            Dispatcher.UIThread.RunJobs();
        }
        for (var guard = 0; guard < 5 && Popups().Count > 0; guard++)
        {
            foreach (var popup in Popups()) (popup.Parent as Popup)?.Close();
            Settle();
        }
        if (Panel.IsOpen) Panel.Close();
        Dispatcher.UIThread.RunJobs();
    }

    public int ViewSize() => Workspace.Active?.View.GetVisualDescendants().OfType<Control>().Count(control => control.IsEffectivelyVisible) ?? 0;

    public IReadOnlyList<Control> Popups() =>
        [.. Window.GetVisualDescendants().OfType<OverlayPopupHost>().Where(popup => popup.IsVisible && popup.Bounds.Width > 0)];

    public Control? Dialog() => Host.IsDialogOpen
        ? Host.GetVisualDescendants().OfType<Button>().Last(button => button.Classes.Contains("dialogClose") && button.FindAncestorOfType<SidePanelView>() is null)
            .GetVisualAncestors().OfType<Border>().First(border => AutomationProperties.GetName(border) is not null)
        : null;

    public async ValueTask DisposeAsync()
    {
        CloseSurfaces();
        Density.Apply(InterfaceDensity.Compact);
        foreach (var document in Workspace.Documents.ToList()) Workspace.Close(document);
        Dispatcher.UIThread.RunJobs();
        Window.Close();
        await _provider.DisposeAsync();
    }
}

internal sealed class DensityReport(string? pictures)
{
    private sealed record Row(string Surface, string Rule, string Element, string Path)
    {
        public SortedSet<InterfaceDensity> Densities { get; } = [];

        public string Detail { get; set; } = string.Empty;
    }

    private readonly Dictionary<string, Row> _rows = [];
    private readonly ILayoutRule[] _rules =
        [new MissingTextRule(), new CutTextRule(), new BrokenWordRule(), new CutOptionRule(), new OutsideRule(), new OverlapRule(), new ScrollBarRule(), new RowRule(), new TouchTargetRule(), new UnreachableRule()];
    private readonly IDensityGrowthRule _growth = new DensityGrowthRule();
    private readonly Dictionary<string, LayoutScene> _compact = [];

    public int Surfaces { get; private set; }

    public void Inspect(string surface, Control root, InterfaceDensity density)
    {
        Surfaces++;
        var scene = new LayoutScene(root);
        foreach (var finding in _rules.SelectMany(rule => rule.Inspect(scene))) Add(surface, finding, density);
        if (density == InterfaceDensity.Compact) _compact[surface] = scene;
        else if (_compact.TryGetValue(surface, out var small))
            foreach (var finding in _growth.Compare(small, scene)) Add(surface, finding, density);
        if (pictures is not null) Picture(surface, root, density);
    }

    private void Picture(string surface, Control root, InterfaceDensity density)
    {
        using var frame = TopLevel.GetTopLevel(root)!.CaptureRenderedFrame();
        if (frame is null) return;
        Directory.CreateDirectory(pictures!);
        frame.Save(Path.Combine(pictures!, string.Concat($"{surface}-{density}".Select(letter => char.IsLetterOrDigit(letter) || letter is '-' or '.' ? letter : '_')) + ".png"), PngBitmapEncoderOptions.Default);
    }

    private void Add(string surface, LayoutFinding finding, InterfaceDensity density)
    {
        var key = $"{surface}\t{finding.Rule}\t{finding.Element}";
        if (!_rows.TryGetValue(key, out var row)) _rows[key] = row = new Row(surface, finding.Rule, finding.Element, finding.Path);
        row.Densities.Add(density);
        row.Detail = finding.Detail;
    }

    public IReadOnlyList<string> Lines() =>
        [.. _rows.Values.OrderBy(row => row.Rule, StringComparer.Ordinal).ThenBy(row => row.Element, StringComparer.Ordinal)
            .Select(row => string.Join('\t', row.Rule, row.Densities.Contains(InterfaceDensity.Compact) ? "already in compact" : "density",
                string.Concat(row.Densities.Select(density => "CMT"[(int)density])), row.Surface, row.Element, row.Detail))];
}

public abstract class DensitySweepTests : IDisposable
{
    private static readonly InterfaceDensity[] Densities = Enum.GetValues<InterfaceDensity>();

    private readonly UiThreadSession _session;
    private readonly string _dataHome = Path.Combine(PulseOffice.Testing.TestTemp.Root, "pulseoffice-density-" + Guid.NewGuid().ToString("N"));

    protected DensitySweepTests(HeadlessDesktopSession headless)
    {
        _session = headless.Session;
        Environment.SetEnvironmentVariable(UserDataPaths.DataHomeVariable, _dataHome);
    }

    public void Dispose()
    {
        GC.SuppressFinalize(this);
        Environment.SetEnvironmentVariable(UserDataPaths.DataHomeVariable, null);
        if (Directory.Exists(_dataHome)) Directory.Delete(_dataHome, recursive: true);
    }

    private static string? OutputFolder => Environment.GetEnvironmentVariable("PULSEOFFICE_DENSITY_OUT") is { Length: > 0 } folder ? folder : null;

    private static readonly string Module = typeof(DensitySweepTests).Assembly
        .GetCustomAttributes(typeof(System.Reflection.AssemblyMetadataAttribute), false)
        .Cast<System.Reflection.AssemblyMetadataAttribute>().Single(attribute => attribute.Key == "PulseOffice.SweepModule").Value!;

    private const int Shards = 8;

    private static readonly IReadOnlyDictionary<string, int> TypicalParts = new Dictionary<string, int>(StringComparer.Ordinal)
    {
        ["sheets"] = 20,
        ["documents"] = 16,
        ["presentations"] = 14,
    };

    public static TheoryData<string, int> Slices(int shard)
    {
        var data = new TheoryData<string, int>();
        var slice = 0;
        void Add(string area, int parts = 1)
        {
            for (var part = 0; part < parts; part++)
                if (slice++ % Shards == shard) data.Add(area, part);
        }
        Add("ribbon", RibbonWidths.Length);
        Add("menus");
        Add("dropdowns");
        Add("panels");
        if (Module == "sheets") Add("settings");
        if (Module == "documents") Add("start");
        foreach (var context in Contexts) Add(context.Name, context.Name == Typical ? TypicalParts[Module] : 1);
        return data;
    }

    private const string Typical = "typical";

    private static readonly int[] RibbonWidths = [1000, 1280, 1920];

    private static readonly string[] SelectionPages = ["format", "pivotFields", "slicerOptions"];

    protected Task Sweep(string area, int part) => _session.Dispatch(async () =>
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        await using var stage = new DensityStage(Module);
        var report = new DensityReport(Environment.GetEnvironmentVariable("PULSEOFFICE_DENSITY_PICTURES") is { Length: > 0 } pictures ? Path.Combine(pictures, Module) : null);
        var notes = new List<string>();
        var language = Environment.GetEnvironmentVariable("PULSEOFFICE_DENSITY_LANGUAGE") is { Length: > 0 } tag ? UiLanguage.Of(tag) : UiLanguage.Italian;
        stage.Speak(language);
        switch (area)
        {
            case "ribbon": await Ribbon(stage, report, RibbonWidths[part]); break;
            case "menus": await Menus(stage, report); break;
            case "dropdowns": await DropDowns(stage, report, notes); break;
            case "settings": await Settings(stage, report); break;
            case "start": Start(stage, report); break;
            case "panels": await Panels(stage, report, DensityContexts.All[0]); break;
            default:
                var context = Contexts.Single(candidate => candidate.Name == area);
                await Commands(stage, report, notes, context, part);
                if (area != Typical) await Panels(stage, report, context);
                break;
        }
        var lines = report.Lines();
        if (OutputFolder is { } folder)
        {
            Directory.CreateDirectory(folder);
            await File.WriteAllLinesAsync(Path.Combine(folder, $"{Module}-{area}-{part}-{language}{(DensityStage.RightToLeft ? "-rtl" : string.Empty)}.tsv"), lines);
            await File.WriteAllLinesAsync(Path.Combine(folder, $"{Module}-{area}-{part}-{language}{(DensityStage.RightToLeft ? "-rtl" : string.Empty)}.notes"), notes.Prepend($"surfaces {report.Surfaces}, {watch.ElapsedMilliseconds} ms"));
            return;
        }
        Assert.True(report.Surfaces > 0 || Only.Length > 0, "nothing was looked at");
        Assert.True(lines.Count == 0, string.Join("\n", lines.Take(60)));
    }, CancellationToken.None);

    private static IEnumerable<IDensityContext> Contexts => DensityContexts.All.Where(context => context.Modules.Contains(Module));

    private static async Task Ribbon(DensityStage stage, DensityReport report, int width)
    {
        stage.Resize(new Size(width, 800));
        foreach (var context in Contexts)
        {
            await stage.Prepare(context);
            foreach (var density in Densities)
            {
                stage.Apply(density);
                var strip = stage.Window.GetVisualDescendants().OfType<RibbonTabStrip>().Single();
                for (var tab = 0; tab < strip.Tabs.Count; tab++)
                {
                    if (context.Name != "typical" && !strip.Tabs[tab].IsContextual) continue;
                    strip.Choose(tab);
                    stage.Settle();
                    report.Inspect($"ribbon {width} {context.Name} {strip.Tabs[tab].Title}", stage.Window.GetVisualDescendants().OfType<RibbonView>().Single(), density);
                }
                if (context.Name != "typical") continue;
                var ribbon = stage.Window.GetVisualDescendants().OfType<RibbonView>().Single();
                ribbon.KeyTips.ShowTabs();
                stage.Settle();
                report.Inspect($"key tips {width}", ribbon, density);
                ribbon.KeyTips.Close();
                stage.Settle();
                report.Inspect($"title bar {width}", stage.Window.GetVisualDescendants().OfType<TitleBar>().Single(), density);
                report.Inspect($"status bar {width}", stage.Window.GetVisualDescendants().OfType<StatusBarView>().Single(), density);
                report.Inspect($"document {width}", stage.Workspace.Active!.View, density);
            }
            stage.Apply(InterfaceDensity.Compact);
        }
    }

    private static async Task Menus(DensityStage stage, DensityReport report)
    {
        await stage.Prepare(DensityContexts.All[0]);
        foreach (var density in Densities)
        {
            stage.Apply(density);
            if (stage.Window.Menus.ShowsDrawerButton)
            {
                await Drawer(stage, report, density);
                continue;
            }
            var bar = stage.Window.GetVisualDescendants().OfType<Menu>().First();
            foreach (var top in bar.Items.OfType<MenuItem>().ToList())
            {
                if (!top.IsVisible) continue;
                top.Open();
                stage.Settle();
                InspectPopups(stage, report, $"menu {top.Header}", density);
                foreach (var group in top.Items.OfType<MenuItem>().Where(item => item.IsVisible && item.IsEnabled && item.ItemCount > 0).ToList())
                {
                    group.Open();
                    stage.Settle();
                    InspectPopups(stage, report, $"menu {top.Header} > {group.Header}", density);
                    group.Close();
                }
                top.Close();
                stage.Settle();
            }
            bar.Close();
        }
    }

    private static async Task Drawer(DensityStage stage, DensityReport report, InterfaceDensity density)
    {
        report.Inspect("menu drawer button", stage.Window.Menus.DrawerButton, density);
        var opening = stage.Window.Menus.OpenDrawerAsync();
        stage.Settle();
        var drawer = stage.Window.Menus.OpenDrawer ?? throw new InvalidOperationException("the menu drawer did not open");
        report.Inspect("menu drawer", stage.Dialog()!, density);
        foreach (var top in drawer.VisibleRows.Where(row => row.IsEffectivelyEnabled).ToList())
        {
            Click(top);
            var branch = (Visual)top.Parent!;
            for (var pass = 0; pass < 6 && Collapsed(drawer, branch).Count > 0; pass++)
                foreach (var nested in Collapsed(drawer, branch)) Click(nested);
            stage.Settle();
            report.Inspect($"menu drawer {AutomationProperties.GetName(top)}", stage.Dialog()!, density);
            Click(top);
        }
        stage.CloseSurfaces();
        await opening;

        void Click(Button row)
        {
            row.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
        }

        static List<Button> Collapsed(PulseOffice.Shell.Surfaces.MenuDrawerView view, Visual branch) =>
            [.. view.VisibleRows.Where(row => row.IsEffectivelyEnabled && branch.IsVisualAncestorOf(row) && row.Classes.Contains("menuDrawerGroup") && !row.Classes.Contains("expanded"))];
    }

    private static void InspectPopups(DensityStage stage, DensityReport report, string name, InterfaceDensity density)
    {
        if (stage.Popups().LastOrDefault() is not { } popup) return;
        report.Inspect(name, popup, density);
    }

    private static async Task DropDowns(DensityStage stage, DensityReport report, List<string> notes)
    {
        foreach (var context in Contexts)
        {
            await stage.Prepare(context);
            foreach (var density in Densities)
            {
                stage.Apply(density);
                var strip = stage.Window.GetVisualDescendants().OfType<RibbonTabStrip>().Single();
                for (var tab = 0; tab < strip.Tabs.Count; tab++)
                {
                    if (context.Name != "typical" && !strip.Tabs[tab].IsContextual) continue;
                    strip.Choose(tab);
                    stage.Settle();
                    foreach (var slot in stage.Window.GetVisualDescendants().OfType<RibbonSlot>().Where(slot => slot is not CommandSlot && slot.IsEffectivelyVisible).ToList())
                    {
                        if (slot.GetVisualDescendants().OfType<Button>().LastOrDefault(button => button.IsEffectivelyVisible && button.IsEffectivelyEnabled) is not { } button) continue;
                        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        stage.Settle();
                        if (stage.Popups().Count == 0 && density == InterfaceDensity.Compact) notes.Add($"no drop-down: {slot.CommandId} ({slot.GetType().Name})");
                        InspectPopups(stage, report, $"drop-down {slot.CommandId}", density);
                        stage.CloseSurfaces();
                    }
                }
            }
            stage.Apply(InterfaceDensity.Compact);
        }
    }

    private static void Start(DensityStage stage, DensityReport report)
    {
        foreach (var width in new[] { 1000, 1280, 1920 })
        {
            stage.Resize(new Size(width, 800));
            foreach (var density in Densities)
            {
                stage.Apply(density);
                report.Inspect($"start page {width}", stage.Window.GetVisualDescendants().OfType<StartView>().Single(), density);
            }
            stage.Apply(InterfaceDensity.Compact);
        }
    }

    private static async Task Panels(DensityStage stage, DensityReport report, IDensityContext context)
    {
        await stage.Prepare(context);
        foreach (var key in stage.Panel.Pages.Where(key => context.Name == Typical || SelectionPages.Contains(key)).ToList())
        {
            stage.Panel.Show(key);
            foreach (var density in Densities)
            {
                stage.Apply(density);
                report.Inspect($"panel {context.Name} {key}", stage.Window.GetVisualDescendants().OfType<SidePanelView>().First(), density);
            }
            stage.Apply(InterfaceDensity.Compact);
        }
    }

    private static async Task Settings(DensityStage stage, DensityReport report)
    {
        await stage.Prepare(DensityContexts.All[0]);
        _ = stage.Executor.ExecuteAsync(stage.Registry.Find(new CommandId("shell.tools.options"))!, stage.Workspace.Context);
        stage.Settle();
        stage.Window.GetVisualDescendants().OfType<SwitchToggle>().First().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        stage.Settle();
        foreach (var density in Densities)
        {
            stage.Apply(density);
            var pages = Pages().Count;
            for (var page = 0; page < pages; page++)
            {
                Pages()[page].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                stage.Settle();
                report.Inspect($"settings page {page + 1}", stage.Dialog()!, density);
            }
        }

        List<Button> Pages() => [.. stage.Dialog()!.GetVisualDescendants().OfType<Button>().Where(button => button.Classes.Contains("settingsNav"))];
    }

    private static async Task Commands(DensityStage stage, DensityReport report, List<string> notes, IDensityContext context, int part)
    {
        await stage.Prepare(DensityContexts.All[0]);
        var typical = Enabled(stage).Select(command => command.Id).ToHashSet();
        if (context.Name != Typical) await stage.Prepare(context);
        var parts = context.Name == Typical ? TypicalParts[Module] : 1;
        var wanted = Enabled(stage)
            .Where(command => (context.Name == Typical || !typical.Contains(command.Id)) && command.Id.Value != "shell.file.quit" && Opens(stage, command))
            .Where((_, index) => index % parts == part).ToList();
        var clean = true;
        foreach (var command in wanted)
        {
            if (!clean && !stage.Restore()) await stage.Prepare(context);
            clean = false;
            if (!command.IsEnabled(stage.Workspace.Context)) continue;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var shown = stage.ViewSize();
            var running = stage.Executor.ExecuteAsync(command, stage.Workspace.Context);
            Control? root = null;
            while (root is null && !(running.IsCompleted && watch.ElapsedMilliseconds > 30) && watch.ElapsedMilliseconds < 1500)
            {
                stage.Settle();
                root = Opened(stage);
                if (root is null) Thread.Sleep(2);
            }
            stage.Settle();
            root = Opened(stage);
            var view = stage.Workspace.Active?.View;
            var inView = root is null && view is not null && Math.Abs(stage.ViewSize() - shown) > 5;
            if (inView) root = view;
            var opened = root is null ? "nothing" : inView ? "view" : root is SidePanelView ? "panel" : stage.Host.IsDialogOpen ? "dialog" : "popup";
            var outcome = running.IsCompletedSuccessfully ? $"{running.Result.Kind} {running.Result.Reason}" : running.Status.ToString();
            notes.Add($"{context.Name}\t{command.Id.Value}\t{opened}\t{stage.Registry.TitleOf(command, stage.Workspace.Context)}\t{outcome}");
            if (root is not null)
                foreach (var density in Densities)
                {
                    stage.Apply(density);
                    if ((inView ? stage.Workspace.Active?.View : Opened(stage)) is not { } surface) break;
                    InspectTabs(stage, report, $"{context.Name} {command.Id.Value}", surface, density);
                }
            stage.Apply(InterfaceDensity.Compact);
        }
    }

    private static List<CommandDefinition> Enabled(DensityStage stage) =>
        [.. stage.Registry.All.Where(command => (command.Module == stage.Kind || command.Module == ModuleKind.Shell) && command.IsEnabled(stage.Workspace.Context))];

    private static readonly string[] Only = (Environment.GetEnvironmentVariable("PULSEOFFICE_DENSITY_ONLY") ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries);

    private static bool Exhaustive => Environment.GetEnvironmentVariable("PULSEOFFICE_DENSITY_ALL") == "1";

    private static bool Opens(DensityStage stage, CommandDefinition command) =>
        Only.Length > 0 ? Only.Contains(command.Id.Value)
        : Exhaustive || SurfaceCommands.Opens(stage.Registry, command, stage.Workspace.Context);

    private static Control? Opened(DensityStage stage) =>
        stage.Dialog() ?? stage.Popups().LastOrDefault()
        ?? (stage.Panel.IsOpen ? stage.Window.GetVisualDescendants().OfType<SidePanelView>().First() : null);

    private static void InspectTabs(DensityStage stage, DensityReport report, string name, Control root, InterfaceDensity density)
    {
        var strip = root is SidePanelView ? null : root.GetVisualDescendants().OfType<PageTabStrip>().FirstOrDefault(tabs => tabs.IsEffectivelyVisible && tabs.Titles.Count > 1);
        if (strip is null)
        {
            report.Inspect(name, root, density);
            return;
        }
        for (var tab = 0; tab < strip.Titles.Count; tab++)
        {
            strip.Select(tab);
            stage.Settle();
            report.Inspect($"{name} [{strip.Titles[tab]}]", root, density);
        }
        strip.Select(0);
        stage.Settle();
    }
}

[Collection(HeadlessDesktopCollection.Name)]
public sealed class DensitySweepShard1(HeadlessDesktopSession headless) : DensitySweepTests(headless)
{
    [Theory]
    [MemberData(nameof(Slices), 0)]
    public Task Every_surface_is_well_laid_out_in_the_three_densities(string area, int part) => Sweep(area, part);
}

[Collection(HeadlessDesktopCollection.Name)]
public sealed class DensitySweepShard2(HeadlessDesktopSession headless) : DensitySweepTests(headless)
{
    [Theory]
    [MemberData(nameof(Slices), 1)]
    public Task Every_surface_is_well_laid_out_in_the_three_densities(string area, int part) => Sweep(area, part);
}

[Collection(HeadlessDesktopCollection.Name)]
public sealed class DensitySweepShard3(HeadlessDesktopSession headless) : DensitySweepTests(headless)
{
    [Theory]
    [MemberData(nameof(Slices), 2)]
    public Task Every_surface_is_well_laid_out_in_the_three_densities(string area, int part) => Sweep(area, part);
}

[Collection(HeadlessDesktopCollection.Name)]
public sealed class DensitySweepShard4(HeadlessDesktopSession headless) : DensitySweepTests(headless)
{
    [Theory]
    [MemberData(nameof(Slices), 3)]
    public Task Every_surface_is_well_laid_out_in_the_three_densities(string area, int part) => Sweep(area, part);
}

[Collection(HeadlessDesktopCollection.Name)]
public sealed class DensitySweepShard5(HeadlessDesktopSession headless) : DensitySweepTests(headless)
{
    [Theory]
    [MemberData(nameof(Slices), 4)]
    public Task Every_surface_is_well_laid_out_in_the_three_densities(string area, int part) => Sweep(area, part);
}

[Collection(HeadlessDesktopCollection.Name)]
public sealed class DensitySweepShard6(HeadlessDesktopSession headless) : DensitySweepTests(headless)
{
    [Theory]
    [MemberData(nameof(Slices), 5)]
    public Task Every_surface_is_well_laid_out_in_the_three_densities(string area, int part) => Sweep(area, part);
}

[Collection(HeadlessDesktopCollection.Name)]
public sealed class DensitySweepShard7(HeadlessDesktopSession headless) : DensitySweepTests(headless)
{
    [Theory]
    [MemberData(nameof(Slices), 6)]
    public Task Every_surface_is_well_laid_out_in_the_three_densities(string area, int part) => Sweep(area, part);
}

[Collection(HeadlessDesktopCollection.Name)]
public sealed class DensitySweepShard8(HeadlessDesktopSession headless) : DensitySweepTests(headless)
{
    [Theory]
    [MemberData(nameof(Slices), 7)]
    public Task Every_surface_is_well_laid_out_in_the_three_densities(string area, int part) => Sweep(area, part);
}
