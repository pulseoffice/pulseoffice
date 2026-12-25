using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using PulseOffice.Localization;
using PulseOffice.Presentations;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;

namespace PulseOffice.Presentations.UI;

public sealed class PresenterWindow : Window, PulseOffice.UI.Controls.Services.IPhysicalArrowKeys
{
    private readonly PresentationWindow _show;
    private readonly ITextCatalog _texts;

    private readonly SlideView _current;
    private Button _mediaButton = null!;
    private readonly SlideView _next;
    private readonly TextBlock _notes = new TextBlock { TextWrapping = TextWrapping.Wrap }.Sized(TextBlock.FontSizeProperty, m => m.FontSize + 6);
    private readonly TextBlock _elapsed = new TextBlock { FontWeight = FontWeight.SemiBold }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeDisplay);
    private readonly TextBlock _slideClock = new TextBlock().Sized(TextBlock.FontSizeProperty, m => m.FontSizeDisplay);
    private readonly TextBlock _counter = new TextBlock { Opacity = 0.75 }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeHeading);
    private readonly TextBlock _timeOfDay = new TextBlock().Sized(TextBlock.FontSizeProperty, m => m.FontSizeDisplay);
    private readonly TextBlock _mediaState = new() { IsVisible = false, Padding = new Thickness(8, 4), Margin = new Thickness(8), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom };
    private Button _timerButton = null!;
    private readonly TextBlock _nextLabel = new TextBlock { Opacity = 0.6 }.Sized(TextBlock.FontSizeProperty, m => m.FontSize + 1);

    private readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();
    private readonly TimeProvider _time = TimeProvider.System;
    private bool _mediaPlaying;
    private readonly DispatcherTimer _timer;
    private TimeSpan _slideStart = TimeSpan.Zero;
    private Slide? _shownSlide;
    private readonly Presentation _deck;
    private readonly ShowSlideSetup _setup = new();
    private readonly DeckSlideTitles _titles = new();
    private readonly IBrush _ink = new SolidColorBrush(Color.FromRgb(236, 238, 244));
    private readonly IBrush _edge = new SolidColorBrush(Color.FromArgb(90, 236, 238, 244));

    private readonly PulseOffice.UI.Controls.Text.Rich.RichTextDisplay _richNotes;

    public PresenterWindow(Presentation deck, ISlideRenderer renderer, PresentationWindow show, ITextCatalog texts, PulseOffice.UI.Controls.Text.Rich.ITextFrameComposer? composer = null)
    {
        _richNotes = new PulseOffice.UI.Controls.Text.Rich.RichTextDisplay(composer ?? new PulseOffice.UI.Controls.Text.Rich.TextFrameComposer(new PulseOffice.Text.Rich.ListLabels()));
        _show = show;
        _texts = texts;
        _deck = deck;

        _current = new SlideView(renderer) { Size = deck.Size, DeckTheme = deck.Theme, Master = deck.Master, Deck = deck, Padding = 0, ShowsPrompts = false };
        _next = new SlideView(renderer) { Size = deck.Size, DeckTheme = deck.Theme, Master = deck.Master, Deck = deck, Padding = 0, ShowsPrompts = false };

        Title = texts["deck.presenter.title"];
        Background = new SolidColorBrush(Color.FromRgb(18, 18, 22));
        RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Dark;
        PulseOffice.UI.Theming.Palette.Apply(Resources, PulseOffice.UI.Theming.PaletteVariant.Dark);
        Width = 1100;
        Height = 680;
        Content = BuildLayout();

        Tint(_notes, _elapsed, _slideClock, _timeOfDay, _counter, _nextLabel, _mediaState);
        _mediaState.Background = Background;
        Styles.Add(new Avalonia.Styling.Style(x => x.OfType<Button>().Class("presenter").Class(":disabled").Template().OfType<Avalonia.Controls.Presenters.ContentPresenter>())
        {
            Setters =
            {
                new Avalonia.Styling.Setter(Avalonia.Controls.Presenters.ContentPresenter.BackgroundProperty, Brushes.Transparent),
                new Avalonia.Styling.Setter(Avalonia.Controls.Presenters.ContentPresenter.BorderBrushProperty, _edge),
            },
        });
        Styles.Add(new Avalonia.Styling.Style(x => x.OfType<Button>().Class("presenter").Class(":disabled"))
        {
            Setters = { new Avalonia.Styling.Setter(OpacityProperty, 0.35) },
        });

        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _timer.Tick += (_, _) => Tick();
        _timer.Start();

        _show.SlideChanged += OnSlideChanged;
        _show.VisualsChanged += OnVisualsChanged;
        AddHandler(KeyDownEvent, OnKeyDown, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        Opened += (_, _) => { _show.Placement.PlacePresenter(this, _show); Refresh(); Focus(); };
    }

    private Control BuildLayout()
    {
        var currentFrame = Framed(new Panel { Children = { _current, _mediaState } });
        var nextFrame = Framed(_next);

        var prev = NavButton(InterfaceGlyphs.ChevronLeft, _texts["deck.presenter.previousStep"], _show.BackExternal);
        var advance = NavButton(InterfaceGlyphs.ChevronRight, _texts["deck.presenter.nextStep"], _show.AdvanceExternal);
        var slides = NavButton(InterfaceGlyphs.Slides, _texts["deck.show.allSlides"], () => { });
        _mediaButton = NavButton(InterfaceGlyphs.Play, _texts["deck.presenter.media"], ToggleMedia);
        var black = NavButton(InterfaceGlyphs.BlackScreen, _texts["deck.presenter.blackScreen"], () => _show.PressKey(Key.B));
        var white = NavButton(InterfaceGlyphs.WhiteScreen, _texts["deck.presenter.whiteScreen"], () => _show.PressKey(Key.W));
        var pen = NavButton(InterfaceGlyphs.Pen, _texts["deck.presenter.pen"], () => _show.PressKey(Key.P));
        var laser = NavButton(InterfaceGlyphs.Pointer, _texts["deck.presenter.laser"], () => _show.PressKey(Key.L));
        var highlighter = NavButton(InterfaceGlyphs.Highlighter, _texts["deck.show.highlighter"], () => _show.PressKey(Key.I));
        _timerButton = NavButton(InterfaceGlyphs.Pause, _texts["deck.presenter.pauseTimer"], ToggleTimer);
        var reset = NavButton(InterfaceGlyphs.Restart, _texts["deck.presenter.resetTimer"], ResetTimer);
        _current.PointerPressed += OnCurrentPressed;
        slides.Click += (_, _) => OpenSlidePicker(slides);

        var timerBox = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 28,
            Children = { Labelled("deck.presenter.elapsed", _elapsed), Labelled("deck.presenter.slideTime", _slideClock), Labelled("deck.presenter.clock", _timeOfDay), _timerButton, reset },
        };
        _timerButton.VerticalAlignment = VerticalAlignment.Bottom;
        reset.VerticalAlignment = VerticalAlignment.Bottom;
        var tools = new StackPanel { Orientation = Orientation.Horizontal, Children = { black, white, pen, highlighter, laser }, Margin = new Thickness(0, 0, 12, 0) };

        var header = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto,Auto,Auto,Auto,Auto,Auto") };
        Grid.SetColumn(timerBox, 0);
        var spacer = new Control();
        Grid.SetColumn(spacer, 1);
        Grid.SetColumn(tools, 2);
        Grid.SetColumn(_counter, 3);
        Grid.SetColumn(prev, 4);
        Grid.SetColumn(advance, 5);
        Grid.SetColumn(slides, 6);
        Grid.SetColumn(_mediaButton, 7);
        header.Children.Add(tools);
        _counter.VerticalAlignment = VerticalAlignment.Center;
        _counter.Margin = new Thickness(0, 0, 12, 0);
        header.Children.Add(timerBox);
        header.Children.Add(spacer);
        header.Children.Add(_counter);
        header.Children.Add(prev);
        header.Children.Add(advance);
        header.Children.Add(slides);
        header.Children.Add(_mediaButton);

        var notesTitle = new TextBlock
        {
            Text = _texts["deck.presenter.notes"],
            Opacity = 0.6,
            Margin = new Thickness(0, 0, 0, 6),
        }.Sized(TextBlock.FontSizeProperty, m => m.FontSize + 1);
        Tint(notesTitle);

        var notesPanel = new StackPanel
        {
            Orientation = Orientation.Vertical,
            Children = { notesTitle, _notes, _richNotes },
        };

        var rightColumn = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto,2*") };
        Grid.SetRow(_nextLabel, 0);
        Grid.SetRow(nextFrame, 1);
        var notesScroll = new ScrollViewer { Content = notesPanel };
        Grid.SetRow(notesScroll, 3);
        _nextLabel.Margin = new Thickness(0, 0, 0, 6);
        rightColumn.Children.Add(_nextLabel);
        rightColumn.Children.Add(nextFrame);
        rightColumn.Children.Add(notesScroll);

        var body = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("2*,*"),
            Margin = new Thickness(0, 16, 0, 20),
        };
        Grid.SetColumn(currentFrame, 0);
        currentFrame.Margin = new Thickness(0, 0, 20, 0);
        Grid.SetColumn(rightColumn, 1);
        body.Children.Add(currentFrame);
        body.Children.Add(rightColumn);

        var root = new Grid { RowDefinitions = new RowDefinitions("Auto,*"), Margin = new Thickness(20, 16, 20, 0) };
        Grid.SetRow(header, 0);
        Grid.SetRow(body, 1);
        root.Children.Add(header);
        root.Children.Add(body);
        return root;
    }

    private static Border Framed(Control child) => new()
    {
        Background = Brushes.Black,
        Child = child,
        CornerRadius = new CornerRadius(4),
        ClipToBounds = true,
    };

    private StackPanel Labelled(string key, TextBlock clock)
    {
        var label = new TextBlock { Text = _texts[key], Opacity = 0.6 }.Sized(TextBlock.FontSizeProperty, m => m.FontSize + 1);
        Tint(label);
        Avalonia.Automation.AutomationProperties.SetLabeledBy(clock, label);
        return new StackPanel { Children = { label, clock } };
    }

    private void OnCurrentPressed(object? sender, Avalonia.Input.PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(_current).Properties.IsLeftButtonPressed) return;
        if (_show.ActivateExternal(_current.ElementAt(e.GetPosition(_current)))) e.Handled = true;
    }

    private void ToggleMedia()
    {
        if (_show.CurrentMedia is [var first, ..]) _show.ActivateExternal(first);
        RefreshMedia();
    }

    public bool TimerRunning => _clock.IsRunning;

    public void ToggleTimer()
    {
        if (_clock.IsRunning) _clock.Stop();
        else _clock.Start();
        _timerButton.Content = new IconView(_clock.IsRunning ? InterfaceGlyphs.Pause : InterfaceGlyphs.Play, m => m.IconSize + 4) { Foreground = _ink };
        var name = _texts[_clock.IsRunning ? "deck.presenter.pauseTimer" : "deck.presenter.resumeTimer"];
        Avalonia.Automation.AutomationProperties.SetName(_timerButton, name);
        ToolTip.SetTip(_timerButton, name);
        Tick();
    }

    public void ResetTimer()
    {
        var running = _clock.IsRunning;
        _clock.Reset();
        if (running) _clock.Start();
        _slideStart = TimeSpan.Zero;
        Tick();
    }

    private void RefreshMedia()
    {
        var session = _show.CurrentSession;
        var playing = session?.IsPlaying == true;
        _mediaState.IsVisible = session is not null;
        if (session is not null)
            _mediaState.Text = (playing ? "\u25B6 " : "\u275A\u275A ") + Format(session.Elapsed) + " / " + Format(session.Window.Length);
        if (playing == _mediaPlaying) return;
        _mediaPlaying = playing;
        _mediaButton.Content = new IconView(playing ? InterfaceGlyphs.Pause : InterfaceGlyphs.Play, m => m.IconSize + 4) { Foreground = _ink };
    }

    public bool ShowsMediaPlaying => _mediaPlaying;

    private Button NavButton(IconGeometry glyph, string name, Action action)
    {
        var button = new Button
        {
            Content = new IconView(glyph, m => m.IconSize + 4) { Foreground = _ink },
            Background = Brushes.Transparent,
            BorderBrush = _edge,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(8, 5, 8, 6),
            Margin = new Thickness(4, 0, 0, 0),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            Classes = { "swatch", "presenter" },
        }.Sized(Button.WidthProperty, m => m.ControlHeight + 20).Sized(Button.HeightProperty, m => m.ControlHeight + 14);
        Avalonia.Automation.AutomationProperties.SetName(button, name);
        ToolTip.SetTip(button, name);
        button.Click += (_, _) => { action(); Focus(); };
        return button;
    }

    private void OpenSlidePicker(Control host)
    {
        IShowSteering steering = _show;
        var menu = new ContextMenu { MaxHeight = 480, Placement = PlacementMode.BottomEdgeAlignedRight };
        var index = 0;
        foreach (var slide in steering.Slides)
        {
            var item = new MenuItem { Header = $"{++index}  {_titles.Of(slide, _texts)}" };
            if (ReferenceEquals(slide, steering.Shown)) item.FontWeight = FontWeight.SemiBold;
            item.Click += (_, _) => steering.Show(slide);
            menu.Items.Add(item);
        }
        menu.Closed += (_, _) =>
        {
            if (ReferenceEquals(host.ContextMenu, menu)) host.ContextMenu = null;
            Focus();
        };
        host.ContextMenu = menu;
        menu.Open(host);
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Source is Button && e.Key is Key.Space or Key.Enter) return;
        if (e.Key is Key.B or Key.W or Key.P or Key.L or Key.I or Key.E or Key.OemPeriod or Key.OemComma
            || e.Key is >= Key.D0 and <= Key.D9 or >= Key.NumPad0 and <= Key.NumPad9
            || e.Key == Key.Enter && (_show.Screen != ShowCurtain.Slide || _show.HasTypedNumber)
            || e.Key == Key.Escape && _show.PointerTool != ShowPointer.None)
        {
            _show.PressKey(e.Key);
            e.Handled = true;
            return;
        }

        switch (e.Key)
        {
            case Key.Right or Key.Down or Key.Space or Key.Enter or Key.PageDown:
                _show.AdvanceExternal();
                break;
            case Key.Left or Key.Up or Key.PageUp or Key.Back:
                _show.BackExternal();
                break;
            case Key.Home:
                _show.FirstExternal();
                break;
            case Key.End:
                _show.LastExternal();
                break;
            case Key.Escape:
                _show.Close();
                break;
            default:
                return;
        }

        e.Handled = true;
    }

    private void OnSlideChanged(object? sender, EventArgs e)
    {
        if (!ReferenceEquals(_show.CurrentSlide, _shownSlide)) _slideStart = _clock.Elapsed;
        Refresh();
    }

    private void OnVisualsChanged(object? sender, EventArgs e)
    {
        if (!ReferenceEquals(_current.Slide, _show.CurrentSlide)) return;
        _current.PlaybackVisual = _show.CurrentVisual;
        _current.InvalidateVisual();
    }

    private void Refresh()
    {
        _shownSlide = _show.CurrentSlide;
        _setup.Show(_current, _deck, _show.CurrentSlide);
        _current.PlaybackVisual = _show.CurrentVisual;
        _setup.Show(_next, _deck, _show.NextSlide);
        var notes = _show.CurrentSlide is { } current && !string.IsNullOrWhiteSpace(current.Notes) ? current : null;
        _notes.Text = _texts["deck.presenter.noNotes"];
        _notes.IsVisible = notes is null;
        _richNotes.IsVisible = notes is not null;
        if (notes is not null)
            _richNotes.Show(notes.NotesText, new PulseOffice.UI.Controls.Text.Rich.InkTextTheme(_deck.ThemeOf(notes), Ink(), string.Empty), _notes.FontSize / NotesMaster.DefaultFontSize);
        _nextLabel.Text = _show.NextSlide is null
            ? _texts["deck.presenter.end"]
            : _texts["deck.presenter.next"];
        _counter.Text = $"{_show.SlideNumber} / {_show.SlideTotal}";
        _mediaButton.IsEnabled = _show.CurrentMedia.Count > 0;
        RefreshMedia();
    }

    private void Tick()
    {
        _elapsed.Text = Format(_clock.Elapsed);
        _slideClock.Text = Format(_clock.Elapsed - _slideStart);
        _timeOfDay.Text = _time.GetLocalNow().ToString("t", System.Globalization.CultureInfo.CurrentCulture);
        RefreshMedia();
    }

    private static string Format(TimeSpan span) => $"{(int)span.TotalMinutes:00}:{span.Seconds:00}";

    private uint Ink() => _ink is ISolidColorBrush brush ? brush.Color.ToUInt32() : 0xFFFFFFFF;

    private void Tint(params TextBlock[] blocks)
    {
        foreach (var block in blocks) block.Foreground = _ink;
    }

    protected override void OnClosed(EventArgs e)
    {
        _timer.Stop();
        _show.SlideChanged -= OnSlideChanged;
        _show.VisualsChanged -= OnVisualsChanged;
        base.OnClosed(e);
    }
}
