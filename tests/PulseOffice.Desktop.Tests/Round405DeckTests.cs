using Avalonia;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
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
public sealed class Round405DeckTests : IDisposable
{
    private readonly UiThreadSession _session;
    private readonly string _dataHome = Path.Combine(PulseOffice.Testing.TestTemp.Root, "pulseoffice-round405-" + Guid.NewGuid().ToString("N"));

    public Round405DeckTests(HeadlessDesktopSession headless)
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

    private static PulseOffice.Exchange.ExchangeCell Text(string text) => new() { Kind = PulseOffice.Exchange.ExchangeCellKind.Text, Text = text };

    [Fact]
    public async Task A_pasted_range_fills_the_empty_content_placeholder_at_its_width() => await _session.Dispatch(async () =>
    {
        await using var deck = await Open();
        var slide = deck.ContentSlide();
        var body = slide.Elements.OfType<TextElement>().Single(element => element.Text.Role == PlaceholderRole.Body);
        var package = new PulseOffice.Exchange.ExchangePackage
        {
            Id = "range",
            Content = new PulseOffice.Exchange.CellRangeContent
            {
                SheetName = "Sheet1",
                RowCount = 3,
                ColumnCount = 3,
                Rows = [[Text("Item"), Text("Qty"), Text("Price")], [Text("Apple"), Text("3"), Text("1.5")], [Text("Pear"), Text("10"), Text("2.25")]],
            },
        };
        var exchange = deck.Service<IEnumerable<PulseOffice.Exchange.IExchangeParticipant>>().Single(participant => participant.Module == PulseOffice.Foundation.Modules.ModuleKind.Presentations);
        Assert.True(exchange.Receive(package, PulseOffice.Exchange.ExchangePasteMode.Table));
        deck.Settle();

        var placed = deck.Slide.Elements.OfType<ObjectElement>().Single(element => element.Content is DataTableObject);
        Assert.DoesNotContain(deck.Slide.Elements, element => element.Id == body.Id);
        Assert.Equal(body.Bounds.Left, placed.Bounds.Left);
        Assert.Equal(body.Bounds.Width, placed.Bounds.Width);
        Assert.True(placed.Bounds.Bottom.Value <= deck.Target.Deck.Size.Height.Value);
    }, CancellationToken.None);

    [Fact]
    public async Task The_last_row_line_of_a_table_leaves_the_frame_bottom_to_the_resize_handles() => await _session.Dispatch(async () =>
    {
        await using var deck = await Open();
        var element = new ObjectElement
        {
            Id = deck.Target.Deck.NextId(),
            Bounds = new DocumentRect(Twip.FromCentimeters(2), Twip.FromCentimeters(2), Twip.FromCentimeters(8), Twip.FromCentimeters(3)),
            ZOrder = deck.Slide.Elements.Count,
            Content = new DataTableObject
            {
                Id = "edges",
                Query = new DataQuerySource { ConnectionId = string.Empty, Sql = string.Empty },
                Snapshot = new DataSnapshot { Columns = [new DataColumn("A", DataValueKind.Text), new DataColumn("B", DataValueKind.Text)], Rows = [["1", "2"], ["3", "4"]] },
            },
        };
        deck.Target.Actions.InsertElement(deck.Slide, element);
        deck.Target.Select([element]);
        deck.Settle();

        var edges = deck.Window.GetVisualDescendants().OfType<DeckView>().Single().TableEdges;
        Assert.True(edges.IsShown);
        Assert.Equal(2, edges.Grid.Rows.Count);
        Assert.Single(edges.Grid.Columns);
        Assert.True(edges.Grid.Rows.Max(line => line.Position) < edges.Table!.Value.Bottom - 1);
    }, CancellationToken.None);
}
