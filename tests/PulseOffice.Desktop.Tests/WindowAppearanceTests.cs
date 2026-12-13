using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PulseOffice.Foundation.Modules;
using PulseOffice.Presentations;
using PulseOffice.Presentations.UI;
using PulseOffice.Presentations.UI.Motion;
using PulseOffice.Settings;
using PulseOffice.Shell;
using PulseOffice.Testing;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Fields;
using PulseOffice.UI.Controls.History;
using PulseOffice.UI.Controls.Panels;
using PulseOffice.UI.Controls.Zoom;
using PulseOffice.UI.Theming;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class WindowAppearanceTests : IDisposable
{
    private readonly UiThreadSession _session;
    private readonly string _dataHome = Path.Combine(Path.GetTempPath(), "pulseoffice-appearance-" + Guid.NewGuid().ToString("N"));

    public WindowAppearanceTests(HeadlessDesktopSession headless)
    {
        _session = headless.Session;
        Environment.SetEnvironmentVariable(UserDataPaths.DataHomeVariable, _dataHome);
    }

    public void Dispose()
    {
        Environment.SetEnvironmentVariable(UserDataPaths.DataHomeVariable, null);
        if (Directory.Exists(_dataHome)) Directory.Delete(_dataHome, recursive: true);
    }

    [Fact]
    public Task An_unfocused_window_keeps_its_own_accent_zoom_and_history() => _session.Dispatch(async () =>
    {
        await using var suite = await new ExchangeSuiteFactory().Open();
        try
        {
            var sheets = Assert.IsType<ShellWindow>(suite.Service<IShellWindowHost>().Primary);
            suite.Activate(ModuleKind.Sheets);
            suite.Service<ISidePanelHost>().Show(HistoryPanel.PageKey);
            Settle(sheets);
            var green = Accent(sheets);
            var zoom = Zoom(sheets);
            var steps = Rows(sheets);

            var slides = Assert.IsType<ShellWindow>(suite.Service<IShellWindowHost>().TearOff(suite.Document(ModuleKind.Presentations), new PixelPoint(60, 60)));
            Settle(slides);
            var target = suite.Service<IActiveDeckContext>().Target!;
            target.Actions.AddSlide(SlideLayout.TitleOnly, 0);
            Settle(slides);
            Settle(sheets);

            Assert.Equal(Shade(suite, ModuleKind.Sheets), green);
            Assert.Equal(green, Accent(sheets));
            Assert.Equal(Shade(suite, ModuleKind.Presentations), Accent(slides));
            Assert.Equal(zoom, Zoom(sheets));
            Assert.NotEqual(zoom, Zoom(slides));
            Assert.Equal(steps, Rows(sheets));

            sheets.Activate();
            Settle(sheets);
            Assert.Equal(zoom, Zoom(sheets));
            Assert.Equal(Shade(suite, ModuleKind.Presentations), Accent(slides));
        }
        finally
        {
            foreach (var workspace in suite.Service<IWorkspaceSet>().Workspaces.Reverse().ToList())
                foreach (var document in workspace.Documents.ToList()) workspace.Close(document);
            Dispatcher.UIThread.RunJobs();
        }
    }, CancellationToken.None);

    [Fact]
    public Task The_slide_pane_gives_way_to_the_slide_and_keeps_its_remembered_width() => _session.Dispatch(async () =>
    {
        await using var suite = await new ExchangeSuiteFactory().Open();
        var sizes = suite.Service<IDeckPaneSizes>();
        sizes.SlidePane = 420;
        var document = await suite.OpenAnother(ModuleKind.Presentations);
        var shell = Assert.IsType<ShellWindow>(suite.Service<IShellWindowHost>().Primary);
        var pane = document.View.GetVisualDescendants().OfType<PaneGrip>().First().GetVisualAncestors().OfType<Border>().First();

        shell.Width = 1600;
        Settle(shell);
        Assert.Equal(420, pane.Bounds.Width, 0);

        shell.Width = 960;
        Settle(shell);
        Assert.True(pane.Bounds.Width < 420);
        Assert.True(document.View.Bounds.Width - 240 - pane.Bounds.Width >= 320);
        Assert.Equal(420, sizes.SlidePane);

        shell.Width = 1600;
        Settle(shell);
        Assert.Equal(420, pane.Bounds.Width, 0);
    }, CancellationToken.None);

    [Fact]
    public Task Deck_dialogs_give_their_fields_and_titles_room() => _session.Dispatch(async () =>
    {
        await using var suite = await new ExchangeSuiteFactory().Open();
        var deck = suite.Deck.Deck;
        var texts = suite.Service<PulseOffice.Localization.ITextCatalog>();
        var shows = new CustomShowsView(deck, texts, suite.Service<IDeckSlidePictures>(), suite.Service<ICustomShowEditing>());
        shows.AddShow();
        var window = Host(shows, shows.PreferredWidth!.Value - 40);
        var heading = shows.GetVisualDescendants().OfType<TextBlock>().First(text => text.Text == texts["deck.customShows.inDeck"].ToUpperInvariant());
        Assert.True(((Control)heading.Parent!).Bounds.Width >= 190);
        window.Close();

        var transition = suite.Service<IDeckMotionEditors>().TransitionDialog(deck, deck.Slides[0]);
        window = Host(transition, 918);
        Assert.True(transition.Editor.Settings.Bounds.Width >= 263);
        var columns = transition.Editor.TransitionGallery.Columns;
        Assert.InRange(columns, 2, 3);
        foreach (var field in new[] { transition.Editor.Duration, transition.Editor.AdvanceAfter }) AssertApart(field);
        window.Width = 700;
        Settle(window);
        Assert.All(transition.GetVisualDescendants().OfType<MeasureField>(), AssertApart);
        window.Close();
    }, CancellationToken.None);

    [Fact]
    public Task Text_and_combo_boxes_share_the_accent_focus_ring_in_every_module() => _session.Dispatch(async () =>
    {
        await using var suite = await new ExchangeSuiteFactory().Open();
        var text = new TextBox();
        var combo = new ComboBox { ItemsSource = new[] { "a" } };
        var window = Host(new StackPanel { Children = { text, combo } }, 300);
        foreach (var module in new[] { ModuleKind.Sheets, ModuleKind.Documents, ModuleKind.Presentations })
        {
            suite.Service<IAccentService>().SetModule(window, module);
            var accent = Accent(window);
            Assert.Equal(accent, Ring(window, text, "PART_BorderElement"));
            Assert.Equal(accent, Ring(window, combo, "Background"));
        }
        Assert.Null(combo.FocusAdorner);
        var application = Application.Current!;
        var shared = ((ISolidColorBrush)application.FindResource(AccentService.AccentKey)!).Color;
        Assert.All(AccentService.AccentFilledControls, key =>
        {
            Assert.True(application.TryGetResource(key, application.ActualThemeVariant, out var found), key);
            Assert.Equal(shared, Assert.IsAssignableFrom<ISolidColorBrush>(found).Color);
        });
        window.Close();
    }, CancellationToken.None);

    private static Color Ring(Window window, Control field, string part)
    {
        field.Focus(Avalonia.Input.NavigationMethod.Tab);
        Settle(window);
        var border = field.GetVisualDescendants().OfType<Border>().Single(candidate => candidate.Name == part);
        border.Transitions = null;
        Settle(window);
        return Assert.IsAssignableFrom<ISolidColorBrush>(border.BorderBrush).Color;
    }

    private static void AssertApart(MeasureField field)
    {
        var slider = field.GetVisualDescendants().OfType<Slider>().Single();
        if (!slider.IsVisible) return;
        var frame = field.GetVisualDescendants().OfType<Border>().First(border => border.Classes.Contains("measureFrame"));
        Assert.True(slider.TranslatePoint(default, field)!.Value.X >= frame.TranslatePoint(new Point(frame.Bounds.Width, 0), field)!.Value.X);
        Assert.True(slider.TranslatePoint(new Point(slider.Bounds.Width, 0), field)!.Value.X <= field.Bounds.Width + 0.5);
    }

    private static Window Host(Control content, double width)
    {
        var window = new Window { Width = width, Height = 560, Content = content };
        window.Show();
        Settle(window);
        return window;
    }

    private static void Settle(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
    }

    private static Color Shade(ExchangeSuite suite, ModuleKind module) =>
        suite.Service<IAccentPalette>().For(Color.Parse(ModuleIdentity.For(module).AccentHex), suite.Service<IThemeService>().Variant).Fill;

    private static Color Accent(Window window) => Assert.IsAssignableFrom<ISolidColorBrush>(window.FindResource(AccentService.AccentKey)).Color;

    private static string? Zoom(Window window) =>
        window.GetVisualDescendants().OfType<StatusZoomButton>().Single().GetVisualDescendants().OfType<TextBlock>().FirstOrDefault()?.Text;

    private static IReadOnlyList<string> Rows(Window window) =>
        [.. window.GetVisualDescendants().OfType<HistoryPanel>().Single().Rows.Select(row => row.Title)];
}
