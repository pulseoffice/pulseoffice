using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.Localization;
using PulseOffice.Presentations;
using PulseOffice.Presentations.UI.Motion;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Choices;
using PulseOffice.UI.Controls.Dialogs;
using PulseOffice.UI.Controls.Fields;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Tabs;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;

namespace PulseOffice.Presentations.UI.Design;

public sealed record ShowSetupResult(ShowSetup Setup, int MonitorIndex, IReadOnlyList<CustomShow>? Shows = null, CustomShow? Present = null);

public sealed record ShowScreen(string Name, int Width, int Height, bool Primary);

public sealed record ShowSetupServices(IDeckSlidePictures Pictures, IMeasureUnits Units, IIconCatalog Icons, ITextCatalog Texts, ICustomShowEditing CustomShows);

public sealed class ShowSetupView : UserControl, IDialogContent, IDialogFooterOwner, IDialogSizeHint
{
    private const double ThumbnailWidth = 96;

    private static readonly IReadOnlyList<(string Key, string Hex)> Pens =
    [
        ("red", "#E11D2E"), ("green", "#16A34A"), ("blue", "#2563EB"), ("amber", "#F59E0B"), ("white", "#FFFFFF"),
    ];

    private readonly ShowSetupServices _services;
    private readonly Presentation _deck;
    private readonly StackPanel _rangeCards = new() { Spacing = 6 };
    private readonly MeasureField _from;
    private readonly MeasureField _to;
    private readonly ContentControl _fromPicture = new();
    private readonly ContentControl _toPicture = new();
    private readonly Control _rangeRow;
    private readonly IconChoiceGroup _advance;
    private readonly CheckBox _loop = new();
    private readonly IconChoiceGroup _kind;
    private readonly ComboBox _customShow = new() { MinWidth = 0, HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly CheckBox _withoutAnimation = new();
    private readonly MeasureField _loopPause;
    private readonly MeasureField _kioskRestart;
    private readonly SwatchStrip _pen;
    private readonly ComboBox _screens = new() { MinWidth = 0, HorizontalAlignment = HorizontalAlignment.Stretch, ItemTemplate = new PulseOffice.UI.Controls.Text.FittedTextTemplates().Trimmed };
    private readonly int _initialMonitor;
    private readonly CustomShowsView _shows;
    private readonly PageTabStrip _tabs;
    private readonly TextBlock _note;
    private readonly DialogScroller _settings;
    private bool _custom;

    public ShowSetupView(Presentation deck, int monitorIndex, ShowSetupServices services, int initialTab = 0)
    {
        _deck = deck ?? throw new ArgumentNullException(nameof(deck));
        _services = services ?? throw new ArgumentNullException(nameof(services));
        _initialMonitor = monitorIndex;
        var setup = deck.Setup;
        var count = Math.Max(1, deck.Slides.Count);
        _custom = setup.HasRange;

        _from = SlideNumber(setup.FromSlide > 0 ? setup.FromSlide : 1, count, Texts["deck.setup.from"]);
        _to = SlideNumber(setup.ToSlide > 0 ? setup.ToSlide : count, count, Texts["deck.setup.to"]);
        _from.ValueCommitted += (_, _) => Refresh();
        _to.ValueCommitted += (_, _) => Refresh();
        _rangeRow = RangeRow();

        _advance = new IconChoiceGroup(
            [
                new IconChoice("timings", "deck.motion.advance.afterTime", Texts["deck.setup.advance.timings"]),
                new IconChoice("manual", "deck.motion.advance.onClick", Texts["deck.setup.advance.manual"]),
            ],
            services.Icons, Texts["deck.setup.advance"], setup.Advance == ShowAdvanceMode.Manual ? 1 : 0, showLabels: true);
        _kind = new IconChoiceGroup(
            [
                new IconChoice("speaker", "deck.setup.speaker", Texts["deck.setup.kind.speaker"]),
                new IconChoice("window", "deck.setup.window", Texts["deck.setup.kind.window"]),
                new IconChoice("kiosk", "deck.setup.kiosk", Texts["deck.setup.kind.kiosk"]),
            ],
            services.Icons, Texts["deck.setup.kind"], (int)setup.Kind, showLabels: true);
        _shows = new CustomShowsView(deck, services.Texts, services.Pictures, services.CustomShows);
        _shows.Completed += (_, value) =>
        {
            if (value is CustomShowsResult { Present: { } present }) Completed?.Invoke(this, Result() with { Present = present });
        };
        RefreshCustomShows(setup.CustomShowName);
        AutomationProperties.SetName(_customShow, Texts["deck.setup.customShow"]);
        _loop.Content = Texts["deck.setup.loop"];
        _loop.IsChecked = setup.Loop;
        _loop.IsCheckedChanged += (_, _) => RefreshLooping();
        _kind.SelectionChanged += (_, _) => RefreshLooping();
        _loopPause = Seconds(setup.LoopPauseMs / 1000.0, 3600, Texts["deck.setup.loopPause"], [0, 1, 2, 5, 10, 30, 60]);
        _kioskRestart = Seconds(setup.KioskRestartMs / 1000.0, 86400, Texts["deck.setup.kioskRestart"], [30, 60, 120, 300, 600]);
        _withoutAnimation.Content = Texts["deck.setup.noAnimation"];
        _withoutAnimation.IsChecked = setup.WithoutAnimation;

        var known = Pens.FirstOrDefault(pen => string.Equals(pen.Hex, setup.PenColor, StringComparison.OrdinalIgnoreCase));
        _pen = new SwatchStrip(
            [.. Pens.Select(pen => new Swatch(pen.Key, Texts[$"deck.setup.pen.{pen.Key}"], pen.Hex))],
            services.Texts, Texts["deck.setup.pen"], known.Key);
        if (known.Key is null) _pen.Choose(setup.PenColor);

        AutomationProperties.SetName(_screens, Texts["deck.setup.screen"]);
        AttachedToVisualTree += (_, _) => LoadScreens(TopLevel.GetTopLevel(this)?.Screens?.All
            .Select((screen, index) => new ShowScreen(Texts.Format("deck.setup.screenName", index + 1), screen.Bounds.Width, screen.Bounds.Height, screen.IsPrimary))
            .ToList() ?? []);
        LoadScreens([]);

        var slides = new DialogSection(Texts["deck.setup.slides"]);
        slides.Add(null, _rangeCards, DialogRowKind.Wide);
        slides.Add(null, _rangeRow, DialogRowKind.Wide);
        slides.Add(Texts["deck.setup.customShow"], _customShow, editorWidth: 220);
        slides.Add(Texts["deck.setup.kind"], _kind, DialogRowKind.Wide, editorWidth: 320);
        var advance = new DialogSection(Texts["deck.setup.advance"]);
        advance.Add(null, _advance, DialogRowKind.Wide, editorWidth: 320);
        advance.Add(null, _loop, DialogRowKind.Wide);
        advance.Add(Texts["deck.setup.loopPause"], _loopPause, editorWidth: 200);
        advance.Add(Texts["deck.setup.kioskRestart"], _kioskRestart, editorWidth: 200);
        advance.Add(null, _withoutAnimation, DialogRowKind.Wide);
        var screen = new DialogSection(Texts["deck.setup.screens"]);
        screen.Add(Texts["deck.setup.screen"], _screens, editorWidth: 260);
        screen.Add(Texts["deck.setup.pen"], _pen, editorWidth: 260);

        var left = new StackPanel { Children = { slides } }.Sized(StackPanel.SpacingProperty, m => m.SpacingLarge);
        var right = new StackPanel { Children = { advance, screen } }.Sized(StackPanel.SpacingProperty, m => m.SpacingLarge);
        Grid.SetIsSharedSizeScope(left, true);
        Grid.SetIsSharedSizeScope(right, true);
        var layout = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*") }.Sized(Grid.ColumnSpacingProperty, m => m.SpacingLarge * 2);
        Grid.SetColumn(right, 1);
        layout.Children.Add(left);
        layout.Children.Add(right);
        _settings = new DialogScroller(layout);
        var pages = new Panel { Children = { _settings, _shows } }.Sized(Panel.MarginProperty, m => new Thickness(0, m.SpacingMedium, 0, 0));
        _tabs = new PageTabStrip([Texts["deck.setup.tab.settings"], Texts["deck.setup.tab.customShows"]], Math.Clamp(initialTab, 0, 1)) { ListName = Texts["a11y.sections"] };
        _tabs.SelectionChanged += (_, index) => ShowTab(index);
        var body = new DockPanel();
        DockPanel.SetDock(_tabs, Dock.Top);
        body.Children.Add(_tabs);
        body.Children.Add(pages);
        Content = body;
        ShowTab(Math.Clamp(initialTab, 0, 1));

        Footer = new DialogFooter()
            .WithCancel(Texts["prompt.cancel"], () => Completed?.Invoke(this, null))
            .WithNote(Note(Tab), out _note)
            .WithAction(Texts["deck.motion.apply"], () => Completed?.Invoke(this, Result()), primary: true);
        BuildCards();
        Refresh();
        RefreshLooping();
    }

    public event EventHandler<object?>? Completed;

    public Control? Footer { get; }

    public double? PreferredWidth => 940;

    public int Tab { get; private set; }

    public CustomShowsView CustomShows => _shows;

    public ComboBox CustomShowChoice => _customShow;

    public bool CustomRange => _custom;

    public MeasureField From => _from;

    public MeasureField To => _to;

    public SwatchStrip Pen => _pen;

    public CheckBox Loop => _loop;

    public IconChoiceGroup Kind => _kind;

    public MeasureField LoopPause => _loopPause;

    public MeasureField KioskRestart => _kioskRestart;

    public ComboBox Screens => _screens;

    public IReadOnlyList<ShowScreen> ScreenList { get; private set; } = [];

    private ITextCatalog Texts => _services.Texts;

    public void ChooseRange(bool custom)
    {
        _custom = custom;
        BuildCards();
        Refresh();
    }

    public void LoadScreens(IReadOnlyList<ShowScreen> screens)
    {
        ScreenList = screens;
        var items = new List<string> { Texts["deck.setup.screenAuto"] };
        items.AddRange(screens.Select(screen => Texts.Format("deck.setup.screenEntry", screen.Name, screen.Width, screen.Height)
            + (screen.Primary ? " · " + Texts["deck.setup.primary"] : string.Empty)));
        var selected = _screens.SelectedIndex >= 0 ? _screens.SelectedIndex : _initialMonitor + 1;
        _screens.ItemsSource = items;
        _screens.SelectedIndex = Math.Clamp(selected, 0, items.Count - 1);
    }

    public string FooterNote => _note.Text ?? string.Empty;

    private string Note(int index) => Texts[index == 0 ? "deck.setup.explanation" : "deck.setup.customShowsExplanation"];

    public void ShowTab(int index)
    {
        Tab = index;
        _tabs.Select(index);
        _settings.IsVisible = index == 0;
        _shows.IsVisible = index == 1;
        if (_note is not null) _note.Text = Note(index);
        if (index == 0) RefreshCustomShows(SelectedShowName());
    }

    private string? SelectedShowName() =>
        _customShow.SelectedIndex > 0 && _customShow.SelectedItem is string name ? name : null;

    private void RefreshCustomShows(string? selected)
    {
        var names = _shows.CurrentShows.Select(show => show.Name).ToList();
        _customShow.ItemsSource = new[] { Texts["deck.setup.customShow.none"] }.Concat(names).ToList();
        _customShow.SelectedIndex = selected is { } named ? names.IndexOf(named) + 1 : 0;
        _customShow.IsEnabled = names.Count > 0;
    }

    public ShowSetupResult Result()
    {
        var shows = _shows.CurrentShows;
        var chosen = SelectedShowName();
        var from = (int)Math.Round(_from.Value);
        var to = Math.Max(from, (int)Math.Round(_to.Value));
        return new ShowSetupResult(_deck.Setup with
        {
            FromSlide = _custom ? from : 0,
            ToSlide = _custom ? to : 0,
            Advance = _advance.SelectedIndex == 1 ? ShowAdvanceMode.Manual : ShowAdvanceMode.UseTimings,
            Loop = _loop.IsChecked == true,
            Kind = (ShowKind)Math.Clamp(_kind.SelectedIndex, 0, (int)ShowKind.Kiosk),
            CustomShowName = chosen is not null && shows.Any(show => show.Name == chosen) ? chosen : null,
            WithoutAnimation = _withoutAnimation.IsChecked == true,
            LoopPauseMs = Milliseconds(_loopPause.Value),
            KioskRestartMs = Milliseconds(_kioskRestart.Value),
            PenColor = _pen.Value ?? _deck.Setup.PenColor,
        }, Math.Max(0, _screens.SelectedIndex) - 1, shows);
    }

    private void BuildCards()
    {
        _rangeCards.Children.Clear();
        foreach (var (custom, key, icon) in new[] { (false, "all", "deck.setup.rangeAll"), (true, "custom", "deck.setup.rangeCustom") })
        {
            var card = new ChoiceOptionCard(new PromptChoice(Texts[$"deck.setup.range.{key}"], custom, IsDefault: custom == _custom)
            {
                Description = Texts[$"deck.setup.range.{key}.description"],
                Icon = icon,
            }, _services.Icons);
            card.Click += (_, _) => ChooseRange(custom);
            _rangeCards.Children.Add(card);
        }
    }

    private Control RangeRow()
    {
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,Auto"), RowDefinitions = new RowDefinitions("Auto,Auto"), RowSpacing = 4 }.Sized(Grid.ColumnSpacingProperty, m => m.SpacingLarge);
        Control Labelled(string label, MeasureField field, ContentControl picture)
        {
            var title = new TextBlock { Text = label }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);
            field.AttachScrubber(title);
            return new StackPanel { Spacing = 4, Children = { title, picture, field } };
        }
        var from = Labelled(Texts["deck.setup.from"], _from, _fromPicture);
        var to = Labelled(Texts["deck.setup.to"], _to, _toPicture);
        Grid.SetColumn(to, 1);
        row.Children.Add(from);
        row.Children.Add(to);
        return row;
    }

    private void Refresh()
    {
        _rangeRow.IsEnabled = _custom;
        _rangeRow.Opacity = _custom ? 1 : 0.5;
        if (_to.Value < _from.Value) _to.Value = _from.Value;
        _fromPicture.Content = Picture((int)Math.Round(_from.Value));
        _toPicture.Content = Picture((int)Math.Round(_to.Value));
    }

    private Control Picture(int number)
    {
        if (_deck.Slides.Count == 0) return new Border().Sized(Border.WidthProperty, m => m.Scaled(ThumbnailWidth));
        var slide = _deck.Slides[Math.Clamp(number - 1, 0, _deck.Slides.Count - 1)];
        var ratio = _deck.Size.Width.Value > 0 ? (double)_deck.Size.Height.Value / _deck.Size.Width.Value : 9.0 / 16.0;
        return new Border
        {
            Background = Brushes.White,
            HorizontalAlignment = HorizontalAlignment.Left,
            Child = _services.Pictures.Create(_deck, slide, ThumbnailWidth, ThumbnailWidth * ratio),
        };
    }

    private void RefreshLooping()
    {
        var kiosk = _kind.SelectedIndex == (int)ShowKind.Kiosk;
        _loopPause.IsEnabled = kiosk || _loop.IsChecked == true;
        _kioskRestart.IsEnabled = kiosk;
    }

    private int Milliseconds(double seconds) => (int)Math.Round(Math.Max(0, seconds) * 1000);

    private MeasureField Seconds(double initial, double maximum, string name, IReadOnlyList<double> presets) =>
        new(new MeasureEntry(new MeasureOptions("s", 0, maximum, 1) { LargeStep = 10, Presets = presets }, _services.Units, CultureInfo.CurrentCulture),
            initial, Texts, name, boxWidth: 64)
        {
            HorizontalAlignment = HorizontalAlignment.Left,
        };

    private MeasureField SlideNumber(int value, int count, string name) =>
        new(new MeasureEntry(new MeasureOptions(string.Empty, 1, count, 1) { Integer = true, LargeStep = 5 }, _services.Units, CultureInfo.CurrentCulture),
            value, Texts, name, boxWidth: 48)
        {
            HorizontalAlignment = HorizontalAlignment.Left,
        };
}
