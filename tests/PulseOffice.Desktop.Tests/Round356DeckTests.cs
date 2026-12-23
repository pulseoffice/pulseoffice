using Avalonia;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Desktop.Composition;
using PulseOffice.Document.Embedding;
using PulseOffice.Foundation.Units;
using PulseOffice.Localization;
using PulseOffice.Presentations;
using PulseOffice.Presentations.UI;
using PulseOffice.Presentations.UI.Design;
using PulseOffice.Presentations.UI.Motion;
using PulseOffice.Settings;
using PulseOffice.Shell;
using PulseOffice.Testing;
using PulseOffice.Text.Rich;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Fonts;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class Round356DeckTests : IDisposable
{
    private readonly UiThreadSession _session;
    private readonly string _dataHome = Path.Combine(PulseOffice.Testing.TestTemp.Root, "pulseoffice-round356-" + Guid.NewGuid().ToString("N"));

    public Round356DeckTests(HeadlessDesktopSession headless)
    {
        _session = headless.Session;
        Environment.SetEnvironmentVariable(UserDataPaths.DataHomeVariable, _dataHome);
    }

    public void Dispose()
    {
        Environment.SetEnvironmentVariable(UserDataPaths.DataHomeVariable, null);
        if (Directory.Exists(_dataHome)) Directory.Delete(_dataHome, recursive: true);
    }

    private sealed class Deck(ServiceProvider provider, CommandRegistry registry, ShellWindow window) : IAsyncDisposable
    {
        public T Service<T>() where T : notnull => provider.GetRequiredService<T>();

        public DeckTarget Target => provider.GetRequiredService<IActiveDeckContext>().Target!;

        public Slide Slide => Target.CurrentSlide()!;

        public ShellWindow Window => window;

        public async Task Run(string id, object? argument = null)
        {
            var workspace = provider.GetRequiredService<IDocumentWorkspace>();
            await provider.GetRequiredService<CommandExecutor>().ExecuteAsync(registry.Find(new CommandId(id))!, workspace.Context with { Argument = argument });
            Settle();
        }

        public void Settle()
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();
        }

        public void Key(Key key, RawInputModifiers modifiers = RawInputModifiers.None)
        {
            window.KeyPress(key, modifiers, PhysicalKey.None, null);
            window.KeyRelease(key, modifiers, PhysicalKey.None, null);
            Settle();
        }

        public void Type(string text)
        {
            window.KeyTextInput(text);
            Settle();
        }

        public Slide ContentSlide()
        {
            Target.Actions.AddSlide(SlideLayout.TitleAndContent, 0);
            Target.GoToSlide(1);
            Settle();
            return Slide;
        }

        public ObjectElement Shape(int left)
        {
            var element = new ObjectElement
            {
                Id = Target.Deck.NextId(),
                Bounds = new DocumentRect(Twip.FromCentimeters(left), Twip.FromCentimeters(12), Twip.FromCentimeters(2), Twip.FromCentimeters(2)),
                ZOrder = Slide.Elements.Count,
                Content = new PulseOffice.Drawing.Shapes.ShapeObject { Id = Target.Deck.NextId(), Shape = PulseOffice.Drawing.Shapes.ShapeKind.Rectangle },
            };
            Target.Actions.InsertElement(Slide, element);
            Settle();
            return element;
        }

        public async ValueTask DisposeAsync()
        {
            window.Close();
            await provider.DisposeAsync();
        }
    }

    private async Task<Deck> Open()
    {
        var provider = ServiceConfiguration.Register(Application.Current!, NullLoggerFactory.Instance, new FontFamilyMappingTable())
            .BuildServiceProvider(ServiceConfiguration.ProviderOptions);
        var registry = new ShellComposition(provider).Compose();
        var window = provider.GetRequiredService<ShellWindow>();
        window.Show();
        var deck = new Deck(provider, registry, window);
        await deck.Run("shell.file.new.presentations");
        return deck;
    }

    [Fact]
    public async Task A_new_table_takes_typing_and_tab_in_its_first_cells_and_has_empty_headers() => await _session.Dispatch(async () =>
    {
        await using var deck = await Open();
        deck.ContentSlide();
        await deck.Run("deck.insert.table", new RibbonTableSize(3, 2));
        var inserted = deck.Slide.Elements.OfType<ObjectElement>().Select(e => e.Content).OfType<DataTableObject>().Single();
        Assert.All(inserted.Snapshot.Columns, column => Assert.Equal(string.Empty, column.Name));
        deck.Type("Voce");
        deck.Key(Key.Tab);
        deck.Type("2027");
        deck.Key(Key.Escape);

        var element = deck.Slide.Elements.OfType<ObjectElement>().Single(e => e.Content is DataTableObject);
        var text = string.Join("|", new SlideTextSources().Of(element).Select(source => source.Text.PlainText));
        Assert.Contains("Voce", text);
        Assert.Contains("2027", text);
    }, CancellationToken.None);

    [Fact]
    public async Task The_presenter_current_slide_hides_what_the_audience_has_not_seen_yet() => await _session.Dispatch(async () =>
    {
        await using var deck = await Open();
        var title = deck.Slide.Placeholder(PulseOffice.Text.Rich.PlaceholderRole.Title)!;
        deck.Target.Actions.AddAnimation(deck.Slide, new AnimationEffect { Id = "a1", TargetId = title.Id, Category = AnimationCategory.Entrance, Preset = "fade" });
        deck.Settle();

        var renderer = new SlideRenderer(deck.Service<PulseOffice.UI.Controls.Shapes.IDrawingObjectRenderer>(), deck.Service<ITextCatalog>());
        var show = new PresentationWindow(deck.Target.Deck, deck.Service<IAnimationScheduler>(), renderer, new PresentationOptions(0)) { Width = 400, Height = 225 };
        show.Show();
        var presenter = new PresenterWindow(deck.Target.Deck, renderer, show, deck.Service<ITextCatalog>());
        presenter.Show();
        deck.Settle();
        try
        {
            var current = Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(presenter).OfType<SlideView>().First();
            Assert.NotNull(current.PlaybackVisual);
            Assert.Equal(show.CurrentVisual!(title.Id).Opacity, current.PlaybackVisual!(title.Id).Opacity);
            Assert.Equal(0, current.PlaybackVisual!(title.Id).Opacity);
        }
        finally
        {
            presenter.Close();
            show.Close();
        }
    }, CancellationToken.None);

    [Fact]
    public async Task The_master_view_opens_from_the_outline_pane_at_the_first_try() => await _session.Dispatch(async () =>
    {
        await using var deck = await Open();
        await deck.Run("deck.view.outline");
        Assert.Equal(DeckViewMode.Outline, deck.Target.ViewMode());

        await deck.Run("deck.view.master");

        Assert.Equal(DeckViewMode.Master, deck.Target.ViewMode());
    }, CancellationToken.None);

    [Fact]
    public void The_slide_sorter_answers_to_its_presentation_program_name() =>
        Assert.Contains("sequenza diapositive", new TextCatalog(UiLanguage.Italian)["command.deck.view.sorter.keywords"]);
}
