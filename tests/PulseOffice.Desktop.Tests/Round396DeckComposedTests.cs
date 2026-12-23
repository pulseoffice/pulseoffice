using Avalonia;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Desktop.Composition;
using PulseOffice.Foundation.Units;
using PulseOffice.Presentations;
using PulseOffice.Presentations.UI;
using PulseOffice.Presentations.UI.Themes;
using PulseOffice.Settings;
using PulseOffice.Shell;
using PulseOffice.Testing;
using PulseOffice.Text.Rich;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Fonts;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class Round396DeckComposedTests : IDisposable
{
    private readonly UiThreadSession _session;
    private readonly string _dataHome = Path.Combine(TestTemp.Root, "pulseoffice-round396-" + Guid.NewGuid().ToString("N"));

    public Round396DeckComposedTests(HeadlessDesktopSession headless)
    {
        _session = headless.Session;
        Environment.SetEnvironmentVariable(UserDataPaths.DataHomeVariable, _dataHome);
    }

    public void Dispose()
    {
        Environment.SetEnvironmentVariable(UserDataPaths.DataHomeVariable, null);
        if (Directory.Exists(_dataHome)) Directory.Delete(_dataHome, recursive: true);
    }

    private sealed class Shell(ServiceProvider provider, ShellWindow window, CommandRegistry registry) : IAsyncDisposable
    {
        public T Service<T>() where T : notnull => provider.GetRequiredService<T>();

        public ShellWindow Window => window;

        public DeckTarget Target => provider.GetRequiredService<IActiveDeckContext>().Target!;

        public async Task Run(string id, object? argument = null)
        {
            var workspace = Service<IDocumentWorkspace>();
            var context = argument is null ? workspace.Context : workspace.Context with { Argument = argument };
            await Service<CommandExecutor>().ExecuteAsync(registry.Find(new CommandId(id))!, context);
            Dispatcher.UIThread.RunJobs();
        }

        public bool Enabled(string id) => registry.Find(new CommandId(id))!.EnabledWhen?.Invoke(Service<IDocumentWorkspace>().Context) ?? true;

        public ValueTask DisposeAsync()
        {
            window.Close();
            return provider.DisposeAsync();
        }
    }

    private async Task<Shell> Open()
    {
        var provider = ServiceConfiguration.Register(Application.Current!, NullLoggerFactory.Instance, new FontFamilyMappingTable())
            .BuildServiceProvider(ServiceConfiguration.ProviderOptions);
        var registry = new ShellComposition(provider).Compose();
        var window = provider.GetRequiredService<ShellWindow>();
        window.Show();
        var shell = new Shell(provider, window, registry);
        await shell.Run("shell.file.new.presentations");
        return shell;
    }

    [Fact]
    public Task A_gallery_theme_keeps_the_edited_master_and_names_it_in_the_interface_language() => _session.Dispatch(async () =>
    {
        await using var shell = await Open();
        var target = shell.Target;
        var master = target.Deck.Master;
        var layout = master.Template(SlideLayout.TitleAndContent);
        var moved = new DocumentRect(Twip.FromCentimeters(2), Twip.FromCentimeters(8), Twip.FromCentimeters(20), Twip.FromCentimeters(3));
        target.Actions.SetPlaceholderBounds(master, layout.Id, 0, moved);
        var custom = target.Actions.Layouts.DuplicateLayout(target.Deck.Master, layout.Id, "Mine")!;
        var spec = (ChoiceSpec)shell.Service<CommandRegistry>().Find(new CommandId("deck.design.themes"))!.RibbonControl!;
        var other = spec.Choices().First(choice => choice.Key != spec.Current());

        await shell.Run("deck.design.themes", other.Key);

        var themed = target.Deck.Master;
        Assert.NotEqual(master.Theme, themed.Theme);
        Assert.Equal(shell.Service<IThemeNames>().Display(themed.Theme), themed.Name);
        Assert.Equal(moved, themed.Template(SlideLayout.TitleAndContent).Placeholders[0].Bounds);
        Assert.Contains(themed.Layouts, each => each.Id == custom.Id && each.Name == "Mine");
    }, CancellationToken.None);

    [Fact]
    public Task The_insert_tab_places_a_shape_on_the_layout_in_master_view() => _session.Dispatch(async () =>
    {
        await using var shell = await Open();
        var target = shell.Target;
        target.SetViewMode(DeckViewMode.Master);
        Dispatcher.UIThread.RunJobs();
        var layoutId = target.MasterLayoutId()!;

        Assert.True(shell.Enabled("deck.insert.shape.rectangle"));
        await shell.Run("deck.insert.shape.rectangle");

        var layout = target.Deck.Master.Layouts.Single(each => each.Id == layoutId);
        Assert.Single(layout.Objects.OfType<ObjectElement>(), element => element.Content is PulseOffice.Drawing.Shapes.ShapeObject);
        Assert.Empty(target.Deck.Slides.SelectMany(slide => slide.Elements).OfType<ObjectElement>());
        target.Actions.History.Undo();
        Assert.DoesNotContain(target.Deck.Master.Layouts.Single(each => each.Id == layoutId).Objects.OfType<ObjectElement>(), element => element.Content is PulseOffice.Drawing.Shapes.ShapeObject { Shape: PulseOffice.Drawing.Shapes.ShapeKind.Rectangle });
    }, CancellationToken.None);

    [Fact]
    public Task Undo_in_the_notes_takes_back_a_ribbon_list_alone_then_the_typing() => _session.Dispatch(async () =>
    {
        await using var shell = await Open();
        var target = shell.Target;
        target.Options.ToggleNotesPane();
        Dispatcher.UIThread.RunJobs();
        var slide = target.CurrentSlide()!;
        var pane = shell.Window.GetVisualDescendants().OfType<DeckNotesPane>().First(each => each.IsVisible);
        pane.Box.Focus();
        Dispatcher.UIThread.RunJobs();
        pane.Box.Text = "abc";
        pane.Box.CaretIndex = 3;
        Dispatcher.UIThread.RunJobs();

        await shell.Run("deck.paragraph.numbering");
        Assert.True(slide.NotesText.Paragraphs[0].Numbered);

        await shell.Run("shell.edit.undo");
        Assert.False(slide.NotesText.Paragraphs[0].Numbered);
        Assert.Equal("abc", slide.NotesText.PlainText);
        Assert.Equal("abc", pane.Box.Text);

        await shell.Run("shell.edit.undo");
        Assert.True(slide.NotesText.IsEmpty);
    }, CancellationToken.None);
}
