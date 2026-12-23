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
public sealed class Round352DeckTests : IDisposable
{
    private readonly UiThreadSession _session;
    private readonly string _dataHome = Path.Combine(PulseOffice.Testing.TestTemp.Root, "pulseoffice-round352-" + Guid.NewGuid().ToString("N"));

    public Round352DeckTests(HeadlessDesktopSession headless)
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
    public Task Master_view_style_buttons_keep_the_placeholder_selected() => _session.Dispatch(async () =>
    {
        await using var deck = await Open();
        await deck.Run("deck.view.master");
        var texts = deck.Service<ITextCatalog>();
        SlideView Canvas() => deck.Window.GetVisualDescendants().OfType<SlideView>().First(view => view.Editable && view.Slide?.Id == "__master__");
        Avalonia.Controls.Button Grow() => deck.Window.GetVisualDescendants().OfType<Avalonia.Controls.Button>()
            .First(button => button.Content as string == texts["command.deck.format.grow.title"]);

        Assert.False(Grow().IsEnabled);
        var title = Canvas().Slide!.Elements.OfType<TextElement>().First(element => element.Text.Role == PlaceholderRole.Title);
        Canvas().EnsureSelected(title);
        deck.Settle();
        var before = deck.Target.Deck.Master.Template(SlideLayout.TitleAndContent).Placeholders.First(placeholder => placeholder.Role == PlaceholderRole.Title).Seed.FontSize;

        Grow().RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Avalonia.Controls.Button.ClickEvent));
        deck.Settle();
        Grow().RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Avalonia.Controls.Button.ClickEvent));
        deck.Settle();

        Assert.NotNull(Canvas().SelectedElement);
        Assert.True(Grow().IsEnabled);
        Assert.Equal(before + 4, deck.Target.Deck.Master.Template(SlideLayout.TitleAndContent).Placeholders.First(placeholder => placeholder.Role == PlaceholderRole.Title).Seed.FontSize);
    }, CancellationToken.None);

    [Fact]
    public Task Tab_in_the_outline_demotes_the_line_and_keeps_focus() => _session.Dispatch(async () =>
    {
        await using var deck = await Open();
        await deck.Run("deck.view.outline");
        var editor = deck.Window.GetVisualDescendants().OfType<DeckOutlineEditor>().First();
        editor.Focus();
        editor.Text = (editor.Text ?? string.Empty) + "\nbullet one";
        editor.CaretIndex = editor.SelectionStart = editor.SelectionEnd = editor.Text.Length;
        deck.Settle();

        deck.Key(Key.Tab);

        Assert.True(editor.IsFocused);
        Assert.EndsWith("\tbullet one", editor.Text, StringComparison.Ordinal);
    }, CancellationToken.None);
}
