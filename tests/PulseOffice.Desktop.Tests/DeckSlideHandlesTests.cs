using PulseOffice.Testing;
using Avalonia.Input;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Foundation.Units;
using PulseOffice.Text.Rich;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Desktop.Composition;
using PulseOffice.Presentations;
using PulseOffice.Presentations.UI;
using PulseOffice.Presentations.UI.Motion;
using PulseOffice.Settings;
using PulseOffice.Shell;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Fonts;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class DeckSlideHandlesTests : IDisposable
{
    private readonly UiThreadSession _session;
    private readonly string _dataHome = Path.Combine(PulseOffice.Testing.TestTemp.Root, "pulseoffice-handles-" + Guid.NewGuid().ToString("N"));

    public DeckSlideHandlesTests(HeadlessDesktopSession headless)
    {
        _session = headless.Session;
        Environment.SetEnvironmentVariable(UserDataPaths.DataHomeVariable, _dataHome);
    }

    public void Dispose()
    {
        PulseOffice.Testing.TestDataHome.Restore();
        if (Directory.Exists(_dataHome)) Directory.Delete(_dataHome, recursive: true);
    }

    private sealed class Shell(ServiceProvider provider, CommandRegistry registry, ShellWindow window) : IAsyncDisposable
    {
        public T Service<T>() where T : notnull => provider.GetRequiredService<T>();

        public DeckTarget Target => provider.GetRequiredService<IActiveDeckContext>().Target!;

        public DeckView View => (DeckView)provider.GetRequiredService<IDocumentWorkspace>().Active!.View;

        public CommandDefinition Command(string id) => registry.Find(new CommandId(id))!;

        public Window Window => window;

        public Slide Slide => Target.CurrentSlide()!;

        public SlideView Canvas => View.GetVisualDescendants().OfType<SlideView>().First(view => view.Editable && view.IsEffectivelyVisible);

        public async Task Run(string id)
        {
            var command = Command(id);
            var workspace = provider.GetRequiredService<IDocumentWorkspace>();
            Assert.True(command.EnabledWhen!(workspace.Context), id);
            await command.Execute(workspace.Context, CancellationToken.None);
            Settle();
        }

        public void Press(Key key, RawInputModifiers modifiers = RawInputModifiers.None)
        {
            window.KeyPress(key, modifiers, PhysicalKey.None, null);
            Settle();
        }

        public void Settle()
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();
        }

        public async ValueTask DisposeAsync()
        {
            window.Close();
            await provider.DisposeAsync();
        }
    }

    private async Task<Shell> Open(bool inspector = true)
    {
        var provider = ServiceConfiguration.Register(Application.Current!, NullLoggerFactory.Instance, new FontFamilyMappingTable())
            .BuildServiceProvider(ServiceConfiguration.ProviderOptions);
        provider.GetRequiredService<ISettingsService>().Set(DeckPaneSettings.InspectorOpen, inspector);
        var registry = new ShellComposition(provider).Compose();
        var window = provider.GetRequiredService<ShellWindow>();
        window.Show();
        var workspace = provider.GetRequiredService<IDocumentWorkspace>();
        await provider.GetRequiredService<CommandExecutor>().ExecuteAsync(registry.Find(new CommandId("shell.file.new.presentations"))!, workspace.Context);
        Dispatcher.UIThread.RunJobs();
        return new Shell(provider, registry, window);
    }

    [Fact]
    public Task A_footer_of_one_slide_is_aligned_formatted_nudged_reset_and_removed() => _session.Dispatch(async () =>
    {
        await using var shell = await Open();
        shell.Target.Actions.SetHeaderFooter(new HeaderFooterSettings { ShowFooter = true, FooterText = "Foot", ShowOnTitleSlide = true });
        shell.Settle();
        var canvas = shell.Canvas;
        canvas.Focus();
        canvas.SelectChrome(ChromeKind.Footer);
        var inherited = shell.Target.Chrome()!.Place;

        await shell.Run("deck.align.top");
        await shell.Run("deck.paragraph.alignRight");
        shell.Press(Key.Down);

        var place = Assert.Single(shell.Slide.Chrome);
        Assert.Equal((new Twip(120), inherited.Bounds.Left, TextAlign.Right), (place.Bounds.Top, place.Bounds.Left, place.Seed.Align));
        Assert.Contains("Foot", canvas.Accessible!.AccessibleValue, StringComparison.Ordinal);
        await shell.Run("deck.chrome.reset");
        Assert.Empty(shell.Slide.Chrome);
        shell.Press(Key.Delete);
        Assert.False(shell.Slide.HeaderFooter!.ShowFooter);
        Assert.Null(shell.Target.Chrome());
    }, CancellationToken.None);

    [Fact]
    public Task In_the_master_view_the_footer_of_the_layout_is_moved_and_its_dialog_opens() => _session.Dispatch(async () =>
    {
        await using var shell = await Open();
        shell.Target.SetViewMode(DeckViewMode.Master);
        shell.Settle();
        shell.Canvas.SelectChrome(ChromeKind.Footer);

        await shell.Run("deck.align.left");

        var places = shell.Canvas.ChromePlaces;
        var master = shell.Target.EditedMaster();
        var layout = master.Layouts.First(each => each.Id == shell.Target.MasterLayoutId());
        Assert.Equal(Twip.Zero, places.Of(master, layout, ChromeKind.Footer, shell.Target.Deck.Size).Bounds.Left);
        Assert.NotEqual(Twip.Zero, places.OfMaster(master, ChromeKind.Footer, shell.Target.Deck.Size).Bounds.Left);
        Assert.Equal(ChromeKind.Footer, shell.Canvas.SelectedChrome);
        Assert.True(shell.Command("deck.insert.headerFooter").EnabledWhen!(shell.Service<IDocumentWorkspace>().Context));
    }, CancellationToken.None);

    [Fact]
    public Task A_motion_path_is_reached_moved_edited_and_deleted_with_the_keyboard() => _session.Dispatch(async () =>
    {
        await using var shell = await Open();
        var box = new ObjectElement
        {
            Id = "box",
            Bounds = new(Twip.FromCentimeters(2), Twip.FromCentimeters(2), Twip.FromCentimeters(4), Twip.FromCentimeters(3)),
            Content = new ShapeObject { Id = "box", Shape = ShapeKind.Rectangle },
        };
        shell.Target.Actions.InsertObject(shell.Slide, box);
        shell.Target.Actions.AddAnimation(shell.Slide, new AnimationEffect { Id = "path", TargetId = "box", Category = AnimationCategory.MotionPath, Preset = MotionPathPresets.Custom, MotionPath = "M 0 0 L 0.2 0 L 0.2 0.2 E" });
        shell.Target.Select([shell.Slide.Find("box")!]);
        shell.Canvas.Focus();
        string Path() => shell.Slide.Animations.Single().MotionPath!;

        shell.Press(Key.Tab);
        Assert.Equal("path", shell.Canvas.SelectedMotionPath?.Effect.Id);
        shell.Press(Key.Right);
        Assert.StartsWith("M 0.00", Path(), StringComparison.Ordinal);
        Assert.Equal(box.Bounds, shell.Slide.Find("box")!.Bounds);
        await shell.Run("deck.object.rotateRight");
        var turned = Path();
        shell.Press(Key.Enter);
        shell.Press(Key.Tab);
        Assert.Equal(1, shell.Service<IDeckDrawingState>().Handle.Node);
        shell.Press(Key.Down);
        Assert.NotEqual(turned, Path());
        shell.Press(Key.Delete);
        Assert.Equal(2, Path().Split('L', 'M').Length - 1);
        shell.Press(Key.Escape);
        shell.Press(Key.Delete);
        Assert.Empty(shell.Slide.Animations);
        Assert.NotNull(shell.Slide.Find("box"));
    }, CancellationToken.None);
}
