using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PulseOffice.Document.Fonts;
using PulseOffice.Foundation.Diagnostics;
using PulseOffice.Localization;
using PulseOffice.Testing;
using PulseOffice.Text.Spelling;
using PulseOffice.Typography.Catalog;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.AutoCorrection;
using PulseOffice.UI.Controls.Dictionaries;
using PulseOffice.UI.Controls.Fonts;
using PulseOffice.UI.Controls.Galleries;
using PulseOffice.UI.Controls.History;
using PulseOffice.UI.Controls.Ribbon;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class LinuxBatteryControlsTests
{
    private static UiThreadSession Session => MacroEventsViewTests.Session;

    private static void Pump(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
    }

    [Theory]
    [InlineData("Write", "Scrittura nelle celle")]
    [InlineData("AddShape", "Inserisci forma")]
    [InlineData("Structure", "Righe e colonne")]
    public void Steps_of_the_scripting_facades_have_a_translated_name(string step, string expected) =>
        Assert.Equal(expected, new HistoryStepNames(new TextCatalog(UiLanguage.Italian)).Phrase(step));

    [Fact]
    public Task A_double_click_on_a_replacement_gives_the_keyboard_to_its_field() => Session.Dispatch(() =>
    {
        var chrome = new AutoCorrectChrome(new TextCatalog(UiLanguage.Italian), new IconCatalog(), DesignTokens.For(InterfaceDensity.Compact));
        var row = new ReplacementRowView(chrome, new ReplacementEntry("zzq", "provax", EntryOrigin.User), (_, _, _) => EntryProblem.None, _ => { });
        var window = new Window { Width = 600, Height = 200, Content = row };
        window.Show();
        Pump(window);

        row.RaiseEvent(new Avalonia.Input.TappedEventArgs(Avalonia.Input.InputElement.DoubleTappedEvent, null!));
        Pump(window);

        Assert.Equal("provax", Assert.IsType<TextBox>(window.FocusManager!.GetFocusedElement()).Text);
        window.Close();
    }, CancellationToken.None);

    private sealed class CountingPainter : IThumbnailPainter<int>
    {
        public int Repaints { get; private set; }

        public Control Create(int item, Size size) => new Border { Width = size.Width, Height = size.Height };

        public void Repaint(Control thumbnail, int item) => Repaints++;
    }

    [Fact]
    public Task Gallery_thumbnails_are_painted_again_when_the_theme_changes() => Session.Dispatch(() =>
    {
        var painter = new CountingPainter();
        var gallery = new ThumbnailGallery<int>([new ThumbnailGalleryItem<int>(1, "a"), new ThumbnailGalleryItem<int>(2, "b")], painter, new GalleryNavigator(),
            new ThumbnailGalleryOptions(), DesignTokens.For(InterfaceDensity.Compact));
        var window = new Window { Width = 600, Height = 300, Content = gallery, RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Light };
        window.Show();
        Pump(window);
        var before = painter.Repaints;

        window.RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Dark;
        Pump(window);

        Assert.Equal(before + 2, painter.Repaints);
        window.Close();
    }, CancellationToken.None);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task A_two_line_label_fits_in_the_band_of_both_layouts(bool compact) => Session.Dispatch(() =>
    {
        var ribbon = new RibbonView(new RibbonServices(new IconCatalog(), new TextCatalog(UiLanguage.Italian), null, new RibbonStripLayout(), new RibbonReductionPlanner(),
            new RibbonSlotCatalog([new CommandSlotFactory()])))
        { Compact = compact };
        var window = new Window { Width = 1200, Height = 400, Content = new DockPanel { LastChildFill = false, Children = { ribbon } } };
        DockPanel.SetDock(ribbon, Dock.Top);
        window.Show();
        ribbon.Update(new RibbonModel([new RibbonTab("Home", [new RibbonGroup("Slides",
            [new RibbonItem(new CommandDefinition { Id = new CommandId("shell.edit.paste"), Execute = (_, _) => Task.CompletedTask }, true, "Opzioni di incolla avanzate", null) { Display = RibbonDisplay.Large }])])]));
        Pump(window);

        var label = ribbon.GetVisualDescendants().OfType<RibbonLargeLabel>().Single();
        var button = label.FindAncestorOfType<Button>()!;
        var bottom = label.TranslatePoint(new Point(0, label.DesiredSize.Height), button)!.Value.Y;

        Assert.True(bottom <= button.Bounds.Height + 0.5, $"label ends at {bottom}, button is {button.Bounds.Height}");
        Assert.True(label.TranslatePoint(default, button)!.Value.Y >= 0);
        window.Close();
    }, CancellationToken.None);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task A_two_line_menu_label_keeps_its_chevron_inside_the_band(bool compact) => Session.Dispatch(() =>
    {
        var ribbon = new RibbonView(new RibbonServices(new IconCatalog(), new TextCatalog(UiLanguage.Italian), null, new RibbonStripLayout(), new RibbonReductionPlanner(),
            new RibbonSlotCatalog([new MenuSlotFactory(), new CommandSlotFactory()])))
        { Compact = compact };
        var window = new Window { Width = 1200, Height = 400, Content = new DockPanel { LastChildFill = false, Children = { ribbon } } };
        DockPanel.SetDock(ribbon, Dock.Top);
        window.Show();
        RibbonItem Entry(string id) => new(new CommandDefinition { Id = new CommandId(id), Execute = (_, _) => Task.CompletedTask }, true, id, null);
        ribbon.Update(new RibbonModel([new RibbonTab("Home", [new RibbonGroup("Appunti",
            [Entry("shell.edit.pasteSpecial") with { Title = "Opzioni di incolla avanzate", Display = RibbonDisplay.Large, Menu = [Entry("a"), Entry("b")] }])])]));
        Pump(window);

        var label = ribbon.GetVisualDescendants().OfType<RibbonLargeLabel>().Single();
        var button = label.FindAncestorOfType<Button>()!;
        var content = (Control)button.Content!;
        var bottom = content.TranslatePoint(new Point(0, content.Bounds.Height), button)!.Value.Y;

        Assert.True(bottom <= button.Bounds.Height + 0.5, $"content ends at {bottom}, button is {button.Bounds.Height}");
        window.Close();
    }, CancellationToken.None);

    private sealed class Lexicon(params string[] words) : IUserDictionary
    {
        private readonly List<string> _words = [.. words];

        public IReadOnlyCollection<string> Words => _words;

        public event EventHandler? Changed;

        public bool Knows(string word) => _words.Contains(word);

        public void Add(string word) => _words.Add(word);

        public bool Remove(string word)
        {
            var removed = _words.Remove(word);
            Changed?.Invoke(this, EventArgs.Empty);
            return removed;
        }
    }

    [Fact]
    public Task Words_added_by_the_user_are_listed_and_removed() => Session.Dispatch(() =>
    {
        var words = new Lexicon("foo", "zork");
        var texts = new TextCatalog(UiLanguage.English);
        var view = new UserWordsView(words, new DialogChrome(new IconCatalog(), DesignTokens.For(InterfaceDensity.Compact)), texts);
        var window = new Window { Width = 500, Height = 400, Content = view };
        window.Show();
        Pump(window);
        Assert.Equal(["foo", "zork"], view.Shown);

        window.GetVisualDescendants().OfType<Button>()
            .Single(button => Avalonia.Automation.AutomationProperties.GetName(button) == texts.Format("dictionaries.words.remove", "foo"))
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

        Assert.Equal(["zork"], view.Shown);
        Assert.False(words.Knows("foo"));
        window.Close();
    }, CancellationToken.None);

    private sealed class CountingCatalog : IFontCatalog
    {
        public int Refreshes { get; private set; }

        public event EventHandler? Changed { add { } remove { } }

        public bool HasDownloads => false;

        public Task<IReadOnlyList<FontFamilyInfo>> ListAsync(CancellationToken ct = default) => Task.FromResult<IReadOnlyList<FontFamilyInfo>>([]);

        public Task RefreshAsync(CancellationToken ct = default)
        {
            Refreshes++;
            return Task.CompletedTask;
        }

        public FontFamilyInfo? Find(string family) => null;

        public Task<OperationResult<IReadOnlyList<EmbeddedFontFile>>> AcquireAsync(FontFamilyInfo family, IProgress<FontProgress>? progress = null, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task<OperationResult<IReadOnlyList<EmbeddedFontFile>>> AcquireLocalAsync(FontFamilyInfo family, CancellationToken ct = default) =>
            throw new NotSupportedException();
    }

    [Fact]
    public Task The_font_window_asks_the_online_services_only_when_online_fonts_are_chosen() => Session.Dispatch(() =>
    {
        var catalog = new CountingCatalog();
        var texts = new TextCatalog(UiLanguage.Italian);
        var descriptions = new FontDescriptions(texts);
        var view = new FontBrowserView("Inter", new FontPickerServices(catalog, null!, null!, null!, null!, descriptions, new IconCatalog(), null!, null!, null!));
        var window = new Window { Width = 1100, Height = 700, Content = view };
        window.Show();
        Pump(window);
        Assert.Equal(0, catalog.Refreshes);

        window.GetVisualDescendants().OfType<Avalonia.Controls.Primitives.ToggleButton>()
            .First(chip => Equals(chip.Content, descriptions.Origin(FontOrigin.Online))).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Pump(window);

        Assert.Equal(1, catalog.Refreshes);
        window.Close();
    }, CancellationToken.None);

    [Fact]
    public Task A_tab_chosen_while_loading_is_not_kept_when_the_document_is_ready() => Session.Dispatch(() =>
    {
        var ribbon = new RibbonView(new RibbonServices(new IconCatalog(), new TextCatalog(UiLanguage.English), null, new RibbonStripLayout(), new RibbonReductionPlanner(),
            new RibbonSlotCatalog([new CommandSlotFactory()])));
        var window = new Window { Width = 1000, Height = 300, Content = ribbon };
        window.Show();
        RibbonTab Tab(string title) => new(title, [new RibbonGroup("g",
            [new RibbonItem(new CommandDefinition { Id = new CommandId("shell.edit." + title), Execute = (_, _) => Task.CompletedTask }, true, title, null)])]);
        var model = new RibbonModel([Tab("Home"), Tab("Insert")]);

        ribbon.Update(model, keepTab: false);
        Pump(window);
        ribbon.Tabs().Single(tab => tab.Title == "Insert").Activate();
        ribbon.Update(model, keepTab: false);
        Assert.Equal("Home", ribbon.CurrentTabTitle);

        ribbon.Tabs().Single(tab => tab.Title == "Insert").Activate();
        ribbon.Update(new RibbonModel([Tab("Home"), Tab("Insert"), Tab("View")]));
        Assert.Equal("Insert", ribbon.CurrentTabTitle);
        window.Close();
    }, CancellationToken.None);
}
