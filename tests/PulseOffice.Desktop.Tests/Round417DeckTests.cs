using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PulseOffice.Agent.Hosting;
using PulseOffice.Agent.UI;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Exchange;
using PulseOffice.Foundation.Modules;
using PulseOffice.Foundation.Units;
using PulseOffice.Localization;
using PulseOffice.Presentations;
using PulseOffice.Presentations.UI;
using PulseOffice.Settings;
using PulseOffice.Testing;
using PulseOffice.UI.Controls.Panels;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class Round417DeckTests : IDisposable
{
    private readonly UiThreadSession _session;
    private readonly string _dataHome = Path.Combine(TestTemp.Root, "pulseoffice-round417-" + Guid.NewGuid().ToString("N"));

    public Round417DeckTests(HeadlessDesktopSession headless)
    {
        _session = headless.Session;
        Environment.SetEnvironmentVariable(UserDataPaths.DataHomeVariable, _dataHome);
    }

    public void Dispose()
    {
        Environment.SetEnvironmentVariable(UserDataPaths.DataHomeVariable, null);
        if (Directory.Exists(_dataHome)) Directory.Delete(_dataHome, recursive: true);
    }

    private static void Settle(ExchangeSuite suite)
    {
        Dispatcher.UIThread.RunJobs();
        suite.Window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
    }

    private static void Press(ExchangeSuite suite, Key key, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        suite.Window.KeyPress(key, modifiers, PhysicalKey.None, null);
        suite.Window.KeyRelease(key, modifiers, PhysicalKey.None, null);
        Settle(suite);
    }

    private static List<ViewportLazySlot> Slots(ExchangeSuite suite) =>
        [.. suite.Window.GetVisualDescendants().OfType<ViewportLazySlot>().Where(slot => slot.IsEffectivelyVisible && slot.Selection is not null)];

    [Fact]
    public Task Slide_lists_delete_and_move_by_keyboard_and_the_sorter_names_its_slides() => _session.Dispatch(async () =>
    {
        await using var suite = await new ExchangeSuiteFactory().Open();
        var deck = suite.Deck.Deck;
        for (var index = 0; index < 5; index++) await suite.Run("deck.slide.add");
        Settle(suite);
        var count = deck.Slides.Count;
        Slots(suite)[deck.IndexOf(suite.Deck.CurrentSlide()!)].Content.Focus();

        Press(suite, Key.Delete);
        Assert.Equal(count - 1, deck.Slides.Count);

        await suite.Run("deck.view.sorter");
        Settle(suite);
        var tiles = Slots(suite);
        Assert.Equal(deck.Slides.Count, tiles.Count);
        Assert.All(tiles, tile => Assert.False(string.IsNullOrEmpty(AutomationProperties.GetName(tile))));
        tiles[deck.IndexOf(suite.Deck.CurrentSlide()!)].Content.Focus();
        Press(suite, Key.Home);
        Assert.Equal(0, deck.IndexOf(suite.Deck.CurrentSlide()!));
        Press(suite, Key.Right);
        Assert.Equal(1, deck.IndexOf(suite.Deck.CurrentSlide()!));
        Press(suite, Key.Right, RawInputModifiers.Shift);
        Press(suite, Key.Back);
        Assert.Equal(count - 3, deck.Slides.Count);
        Press(suite, Key.Enter);
        Assert.Equal(DeckViewMode.Normal, suite.Deck.ViewMode());
    }, CancellationToken.None);

    [Fact]
    public Task A_new_shape_follows_the_theme_and_copied_objects_keep_their_arrangement() => _session.Dispatch(async () =>
    {
        await using var suite = await new ExchangeSuiteFactory().Open();
        var target = suite.Deck;
        var slide = target.CurrentSlide()!;
        var first = new ObjectElement
        {
            Id = "first",
            Content = new ShapeObject { Id = "first", Shape = ShapeKind.Ellipse },
            Bounds = new DocumentRect(Twip.FromPoints(50), Twip.FromPoints(50), Twip.FromPoints(80), Twip.FromPoints(60)),
        };
        target.Actions.InsertObject(slide, first);
        var fill = Assert.IsType<ShapeObject>(slide.Elements.OfType<ObjectElement>().Single(element => element.Id == first.Id).Content).Style.Fill;
        Assert.True(fill.Theme?.Describes(fill.ColorHex));

        var other = new ThemeCatalog().Themes.First(theme => !string.Equals(
            new ThemeColours().Linked(theme, Text.Rich.ColorRole.Accent1).ResolvedHex, fill.ColorHex, StringComparison.OrdinalIgnoreCase));
        target.Actions.ApplyTheme(other, new MasterFactory().CreateStandard(other));
        ShapeFill Now() => ((ShapeObject)slide.Elements.OfType<ObjectElement>().Single(element => element.Id == first.Id).Content).Style.Fill;
        Assert.NotEqual(fill.ColorHex, Now().ColorHex);
        target.Actions.History.Undo();
        Assert.Equal(fill.ColorHex, Now().ColorHex);

        var second = new ObjectElement
        {
            Id = "second",
            Content = new ShapeObject { Id = "second", Shape = ShapeKind.Star5 },
            Bounds = first.Bounds with { Left = first.Bounds.Left + Twip.FromPoints(100), Top = first.Bounds.Top + Twip.FromPoints(50) },
        };
        target.Actions.InsertObject(slide, second);
        target.Select([.. slide.Elements.OfType<ObjectElement>().Where(element => element.Id is "first" or "second")]);
        Assert.True(await suite.Copy(ModuleKind.Presentations));

        Assert.True(await suite.Paste(ModuleKind.Sheets, ExchangePasteMode.Objects));
        var sheet = suite.Sheet;
        var placed = sheet.Objects.Select(item => (X: sheet.Layout.ColumnOffset(item.Anchor.Column) + item.OffsetX, Y: sheet.Layout.RowOffset(item.Anchor.Row) + item.OffsetY)).ToList();
        Assert.Equal((2000, 1000), (placed[1].X.Value - placed[0].X.Value, placed[1].Y.Value - placed[0].Y.Value));

        Assert.True(await suite.Paste(ModuleKind.Documents, ExchangePasteMode.Objects));
        var floated = suite.Folio.Document.Objects.All.ToList();
        Assert.Equal((2000, 1000), (floated[1].Placement.X.Value - floated[0].Placement.X.Value, floated[1].Placement.Y.Value - floated[0].Placement.Y.Value));
    }, CancellationToken.None);

    private sealed class CapturingDialogs : PulseOffice.UI.Controls.Services.IDialogService
    {
        public Control? Shown { get; private set; }

        public bool IsDialogOpen => false;

        public Task<TResult?> ShowAsync<TResult>(Control content, PulseOffice.UI.Controls.Services.DialogOptions options, CancellationToken ct = default)
        {
            Shown = content;
            return Task.FromResult(default(TResult));
        }

        public Task ShowAsync(Control content, PulseOffice.UI.Controls.Services.DialogOptions options, CancellationToken ct = default) => Task.CompletedTask;

        public void Close(object? result)
        {
        }
    }

    private sealed class Inline : IAgentUiThread
    {
        public Task<T> InvokeAsync<T>(Func<Task<T>> work) => work();
    }

    private sealed class Titles : IAgentToolTitles
    {
        public string Of(string tool, string? title) => tool;
    }

    [Fact]
    public Task Enter_on_an_irreversible_agent_request_denies_it() => _session.Dispatch(async () =>
    {
        var dialogs = new CapturingDialogs();
        var texts = new TextCatalog(UiLanguage.English);

        await new DialogAgentConfirmation(dialogs, texts, new Inline(), new Titles())
            .ConfirmAsync(new AgentConfirmationRequest("tool", AgentConfirmationKind.Destructive, "x"), CancellationToken.None);

        var footer = Assert.IsType<PulseOffice.UI.Controls.ChoicePromptView>(dialogs.Shown).Footer!;
        var window = new Window { Content = footer };
        window.Show();
        var chosen = Assert.Single(window.GetVisualDescendants().OfType<Button>(), button => button.IsDefault);
        Assert.Equal(texts["agent.confirm.deny"], chosen.Content);
        window.Close();
    }, CancellationToken.None);
}
