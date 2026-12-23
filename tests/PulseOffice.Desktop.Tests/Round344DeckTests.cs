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
public sealed class Round344DeckTests : IDisposable
{
    private readonly UiThreadSession _session;
    private readonly string _dataHome = Path.Combine(PulseOffice.Testing.TestTemp.Root, "pulseoffice-round344-" + Guid.NewGuid().ToString("N"));

    public Round344DeckTests(HeadlessDesktopSession headless)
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
    public Task Escape_in_a_table_cell_keeps_what_was_typed() => _session.Dispatch(async () =>
    {
        await using var deck = await Open();
        var element = new ObjectElement
        {
            Id = deck.Target.Deck.NextId(),
            Bounds = new DocumentRect(Twip.FromCentimeters(2), Twip.FromCentimeters(2), Twip.FromCentimeters(8), Twip.FromCentimeters(3)),
            ZOrder = deck.Slide.Elements.Count,
            Content = new DataTableObject
            {
                Id = "esc",
                Query = new DataQuerySource { ConnectionId = string.Empty, Sql = string.Empty },
                Snapshot = new DataSnapshot { Columns = [new DataColumn("A", DataValueKind.Text)], Rows = [[""]] },
            },
        };
        deck.Target.Actions.InsertElement(deck.Slide, element);
        deck.Target.Select([element]);
        deck.Target.Options.SetTableCells((element.Id, new PulseOffice.Document.Tables.TableCellRange(0, 0, 0, 0)));
        deck.Settle();

        deck.Type("90");
        deck.Key(Key.Escape);

        var table = (DataTableObject)((ObjectElement)deck.Slide.Find(element.Id)!).Content;
        Assert.Equal("90", table.Snapshot.Rows[0][0]?.ToString());
    }, CancellationToken.None);

    [Fact]
    public Task Tab_at_the_start_of_a_body_paragraph_demotes_it() => _session.Dispatch(async () =>
    {
        await using var deck = await Open();
        var slide = deck.ContentSlide();
        var body = slide.Placeholder(PlaceholderRole.Body)!;
        deck.Target.Select([body]);
        deck.Settle();

        deck.Type("Uno");
        deck.Key(Key.Enter);
        deck.Key(Key.Tab);
        deck.Type("Due");
        deck.Key(Key.Escape);

        var text = slide.Placeholder(PlaceholderRole.Body)!.Text;
        Assert.DoesNotContain('\t', text.PlainText);
        Assert.Equal(1, text.Paragraphs[^1].BulletLevel);
    }, CancellationToken.None);

    [Fact]
    public Task Plain_text_added_to_a_title_takes_the_title_formatting() => _session.Dispatch(async () =>
    {
        await using var deck = await Open();
        var slide = deck.ContentSlide();
        var title = slide.Placeholder(PlaceholderRole.Title)!;
        var expected = title.Text.Paragraphs[0].SingleRun();

        deck.Target.Actions.AppendRun(slide, title.Id, new TextRun("Obiettivi"));

        var runs = slide.Placeholder(PlaceholderRole.Title)!.Text.Paragraphs[0].EffectiveRuns();
        var run = Assert.Single(runs);
        Assert.Equal("Obiettivi", run.Text);
        Assert.Equal(expected.FontSize, run.FontSize);
        Assert.Equal(expected.Bold, run.Bold);
    }, CancellationToken.None);

    [Fact]
    public Task Untitled_slides_are_named_by_their_number_in_the_navigator() => _session.Dispatch(async () =>
    {
        await using var deck = await Open();
        var texts = deck.Service<ITextCatalog>();
        var navigator = new DeckNavigatorSource(deck.Service<IActiveDeckContext>(), texts);

        var item = navigator.Items("slides")[0];

        Assert.EndsWith(texts.Format("deck.navigator.slide", 1), item.Title, StringComparison.Ordinal);
        Assert.DoesNotContain("slide1", item.Title, StringComparison.Ordinal);
    }, CancellationToken.None);

    [Fact]
    public Task Custom_show_buttons_wait_for_a_show_and_the_footer_follows_the_tab() => _session.Dispatch(async () =>
    {
        await using var deck = await Open();
        var view = new ShowSetupView(deck.Target.Deck, -1, deck.Service<ShowSetupServices>(), initialTab: 1);

        Assert.All(view.CustomShows.ShowButtons, button => Assert.False(button.IsEnabled));
        Assert.Equal(deck.Service<ITextCatalog>()["deck.setup.customShowsExplanation"], view.FooterNote);
        view.ShowTab(0);
        Assert.Equal(deck.Service<ITextCatalog>()["deck.setup.explanation"], view.FooterNote);
    }, CancellationToken.None);

    [Fact]
    public Task An_effect_on_several_shapes_animates_each_of_them_together() => _session.Dispatch(async () =>
    {
        await using var deck = await Open();
        var shapes = new[] { deck.Shape(2), deck.Shape(5), deck.Shape(8) };
        deck.Target.Select(shapes);
        deck.Settle();
        var key = deck.Service<DeckMotionCommands>().AnimationChoices().First(choice => choice.Key.StartsWith("Entrance:", StringComparison.Ordinal)).Key;

        var effects = deck.Service<DeckMotionCommands>().EffectsFor(key);

        Assert.Equal(shapes.Select(shape => shape.Id), effects.Select(effect => effect.TargetId));
        Assert.All(effects.Skip(1), effect => Assert.Equal(AnimationTrigger.WithPrevious, effect.Trigger));
        Assert.Equal(effects.Count, effects.Select(effect => effect.Id).Distinct().Count());
    }, CancellationToken.None);

    [Fact]
    public Task A_table_takes_the_place_of_the_empty_content_placeholder() => _session.Dispatch(async () =>
    {
        await using var deck = await Open();
        var slide = deck.ContentSlide();
        var body = slide.Placeholder(PlaceholderRole.Body)!;

        await deck.Run("deck.insert.table", new RibbonTableSize(2, 2));

        Assert.Null(slide.Placeholder(PlaceholderRole.Body));
        var table = slide.Elements.OfType<ObjectElement>().Single(element => element.Content is DataTableObject);
        Assert.Equal(body.Bounds.Left, table.Bounds.Left);
        Assert.Equal(body.Bounds.Top, table.Bounds.Top);
        Assert.Equal(body.Bounds.Width, table.Bounds.Width);
    }, CancellationToken.None);

    [Fact]
    public Task Shapes_are_named_by_kind_and_number_in_the_animation_list() => _session.Dispatch(async () =>
    {
        await using var deck = await Open();
        var first = deck.Shape(2);
        var second = deck.Shape(5);
        var names = deck.Service<IDeckElementNames>();
        var texts = deck.Service<ITextCatalog>();

        Assert.Equal(texts.Format("deck.element.shape", 1), names.Of(deck.Slide, first.Id));
        Assert.Equal(texts.Format("deck.element.shape", 2), names.Of(deck.Slide, second.Id));
    }, CancellationToken.None);
}
