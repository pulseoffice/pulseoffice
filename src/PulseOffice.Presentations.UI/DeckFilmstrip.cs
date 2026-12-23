using PulseOffice.Document.Tables;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.Localization;
using PulseOffice.Presentations;
using PulseOffice.UI.Controls.Tabs;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;
using System;
using System.Linq;
using PulseOffice.Text.Rich;

namespace PulseOffice.Presentations.UI;

internal sealed class DeckFilmstrip(DeckViewState state, IDeckViewHost host, ISlideRenderer renderer, ISlideKeyNavigation slideKeys, PulseOffice.UI.Controls.Services.IContextMenuFactory contextMenus, PulseOffice.UI.Controls.Objects.IAnimatedImageProbe stillImages, DeckSectionHeaders sectionHeaders, SlideStripLayout layout, IDeckPaneSizes sizes)
{
    private readonly SlideDragSession _drag = new(sectionHeaders, state.Deck, state.Actions, horizontal: false)
    {
        Companions = state.DraggedSlides,
    };
    private IReadOnlyList<Control> _frames = [];
    private readonly DeckViewState _state = state;
    private readonly IDeckViewHost _host = host;
    private readonly Presentation _deck = state.Deck;
    private readonly ITextCatalog _texts = state.Texts;
    private readonly ISlideKeyNavigation _slideKeys = slideKeys;
    private readonly PulseOffice.UI.Controls.Services.IContextMenuFactory _contextMenus = contextMenus;

    private readonly DeckSlideTiles _tiles = new(state, renderer, stillImages);

    private readonly StackPanel _filmstrip = new() { Spacing = 2 };
    private SlideView? _currentThumbnail;
    private Control? _currentThumbnailFrame;
    private bool _filmstripHadFocus;
    private PageTabStrip? _paneTabs;
    private ScrollViewer? _slidesScroll;
    private readonly Border _paneHost = new();
    private readonly SlideFrameCache<LazySlideTile> _thumbnails = new();
    private readonly DeckSectionHeaders _headers = sectionHeaders;
    private readonly SlideStripLayout _layout = layout;

    public StackPanel Panel => _filmstrip;

    public SlideView? CurrentThumbnail => _currentThumbnail;

    public Control? CurrentThumbnailFrame => _currentThumbnailFrame;

    public bool HasFocus => _filmstrip.IsKeyboardFocusWithin;

    public void RefreshCaption()
    {
        _paneTabs?.Show(PaneTitles(), _paneTabs.Selected);
        _grip?.Rename(_texts["deck.slides.resize"]);
    }

    public Control? Pane => _paneHost.Child;

    public void ShowPane(Control? pane)
    {
        if (!ReferenceEquals(_paneHost.Child, pane)) _paneHost.Child = pane;
        _paneHost.IsVisible = pane is not null;
        if (_railPanel is not null) _railPanel.Width = FittingWidth(ShownWidth);
        if (_slidesScroll is not null) _slidesScroll.IsVisible = pane is null;
        _syncingTabs = true;
        try
        {
            _paneTabs?.Select(pane is null ? 0 : 1);
        }
        finally
        {
            _syncingTabs = false;
        }
    }

    private bool _syncingTabs;

    private IReadOnlyList<string> PaneTitles() => [_texts["deck.slides"], _texts["deck.slides.outline"]];

    public Border BuildRail()
    {

        var rail = new Grid { RowDefinitions = new RowDefinitions("Auto,*") };

        var caption = new PageTabStrip(PaneTitles(), 0) { ListName = _texts["a11y.sections"] }
            .Sized(PageTabStrip.MarginProperty, m => new Thickness(m.SpacingSmall, m.SpacingSmall, m.SpacingMedium, m.SpacingSmall));
        caption.SelectionChanged += (_, index) =>
        {
            if (!_syncingTabs) _host.SetViewMode(index == 1 ? DeckViewMode.Outline : DeckViewMode.Normal);
        };
        _paneTabs = caption;

        _filmstrip.AddHandler(InputElement.KeyDownEvent, OnFilmstripKey, Avalonia.Interactivity.RoutingStrategies.Bubble);
        Avalonia.Automation.AutomationProperties.SetName(_filmstrip, _texts["deck.slides"]);
        Avalonia.Automation.AutomationProperties.SetControlTypeOverride(_filmstrip, Avalonia.Automation.Peers.AutomationControlType.List);
        var scroll = new ScrollViewer
        {
            Content = new Border
            {
                Child = _filmstrip,
            }.Sized(Border.PaddingProperty, m => new Thickness(m.SpacingSmall, 0, m.SpacingMedium, m.SpacingMedium)),
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
        };

        _slidesScroll = scroll;
        _paneHost.IsVisible = false;
        Grid.SetRow(caption, 0);
        Grid.SetRow(scroll, 1);
        Grid.SetRow(_paneHost, 1);
        rail.Children.Add(caption);
        rail.Children.Add(scroll);
        rail.Children.Add(_paneHost);

        _wantedWidth = Math.Clamp(sizes.SlidePane, DeckPaneSettings.NarrowestPane, DeckPaneSettings.WidestPane);
        var grip = new PulseOffice.UI.Controls.Panels.PaneGrip(_texts["deck.slides.resize"], () => FittingWidth(ShownWidth), Resize,
            () => sizes.SlidePane = _wantedWidth)
        {
            HorizontalAlignment = HorizontalAlignment.Right,
        };

        _grip = grip;

        _railPanel = new Border
        {
            Width = FittingWidth(_wantedWidth),
            Child = new Panel { Children = { rail, grip } },
            BorderThickness = new Thickness(0, 0, 1, 0),
        }
            .Themed(Border.BackgroundProperty, Palette.Keys.Surface)
            .Themed(Border.BorderBrushProperty, Palette.Keys.Border);

        return _railPanel;
    }

    private Border? _railPanel;

    private double _wantedWidth;

    private double _widestFitting = DeckPaneSettings.WidestPane;

    public void FitInto(double room)
    {
        _widestFitting = Math.Clamp(room, DeckPaneSettings.NarrowestPane, DeckPaneSettings.WidestPane);
        if (_railPanel is not null) _railPanel.Width = FittingWidth(ShownWidth);
    }

    private const double OutlineWidth = 360;

    private double _outlineWidth = OutlineWidth;

    private double ShownWidth => _paneHost.IsVisible ? Math.Max(_wantedWidth, _outlineWidth) : _wantedWidth;

    private double FittingWidth(double width) => Math.Clamp(width, DeckPaneSettings.NarrowestPane, _widestFitting);

    private void Resize(double width)
    {
        var fitting = FittingWidth(width);
        if (_railPanel is null || Math.Abs(fitting - _railPanel.Width) < 0.5) return;
        if (_paneHost.IsVisible)
        {
            _outlineWidth = fitting;
            _wantedWidth = Math.Min(_wantedWidth, fitting);
        }
        else _wantedWidth = fitting;
        _railPanel.Width = fitting;
    }

    private PulseOffice.UI.Controls.Panels.PaneGrip? _grip;

    private Slide? _shownSlide;

    public void BuildFilmstrip()
    {
        _filmstripHadFocus |= _filmstrip.IsKeyboardFocusWithin;
        _currentThumbnail = null;
        _currentThumbnailFrame = null;

        var entries = _thumbnails.Refresh(_deck, _state.Current, Thumbnail);
        _frames = [.. entries.Select(entry => entry.Slot)];
        var children = new List<Control>(entries.Count);
        _headers.Begin();
        foreach (var item in _layout.Items(_deck, _state.Current))
        {
            if (item.Header is { } header)
            {
                children.Add(_headers.For(header));
                continue;
            }
            var entry = entries[item.SlideIndex];
            Refresh(entry, item.SlideIndex);
            entry.Slot.SelectionChanged();
            children.Add(entry.Slot);
        }
        _headers.End();

        if (_filmstrip.Children.Count != children.Count || !_filmstrip.Children.Zip(children).All(pair => ReferenceEquals(pair.First, pair.Second)))
        {
            _filmstrip.Children.Clear();
            _filmstrip.Children.AddRange(children);
        }

        if (_currentThumbnailFrame is not { } frame) return;
        if (_state.Current is { } current && !children.Contains(entries[_deck.IndexOf(current)].Slot))
        {
            if (_filmstripHadFocus) _host.FocusDocument();
            _filmstripHadFocus = false;
            return;
        }
        if (!_filmstripHadFocus)
        {
            if (ReferenceEquals(_shownSlide, _state.Current)) return;
            _shownSlide = _state.Current;
            Avalonia.Threading.Dispatcher.UIThread.Post(frame.BringIntoView);
            return;
        }
        _filmstripHadFocus = false;
        _shownSlide = _state.Current;
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            frame.Focus(NavigationMethod.Directional);
            frame.BringIntoView();
        });
    }

    private void OnFilmstripKey(object? sender, KeyEventArgs e)
    {
        if (e.Handled || _state.Current is null) return;
        if (e.Key == Key.Enter && e.KeyModifiers == KeyModifiers.None)
        {
            _host.FocusDocument();
            e.Handled = true;
            return;
        }
        if (e.Key is Key.Up or Key.Down && e.KeyModifiers == KeyModifiers.Shift)
        {
            var next = _deck.IndexOf(_state.Current) + (e.Key == Key.Up ? -1 : 1);
            e.Handled = true;
            if (next < 0 || next >= _deck.Slides.Count) return;
            _state.Slides.ExtendTo(_deck, _state.Current, _deck.Slides[next]);
            _filmstripHadFocus = true;
            _host.GoToSlide(next);
            return;
        }
        if (_slideKeys.Target(e.Key, e.KeyModifiers, _deck.IndexOf(_state.Current), _deck.Slides.Count, listFocused: true) is not { } target) return;
        e.Handled = true;
        if (target == _deck.IndexOf(_state.Current)) return;
        _state.Slides.Collapse(_deck.Slides[target]);
        _filmstripHadFocus = true;
        _host.GoToSlide(target);
    }

    private void Refresh(LazySlideTile entry, int index)
    {
        if (entry.Built is { } built) _tiles.Mark(built);
        Avalonia.Automation.AutomationProperties.SetName(entry.Slot, SlideAccessibleName(entry.Slide, index));
        if (!ReferenceEquals(entry.Slide, _state.Current)) return;
        var tile = entry.Tile;
        _currentThumbnail = tile.Thumb;
        _currentThumbnailFrame = tile.Frame;
        tile.Thumb.LiveText = _host.LiveEditing();
    }

    private LazySlideTile Thumbnail(Slide slide, int index)
    {
        var aspect = (double)_deck.Size.Height.Value / _deck.Size.Width.Value;
        var entry = new LazySlideTile(slide, () => Build(slide, index), width => Math.Max(0, width - 3 * InterfaceMetrics.GetCurrent(_filmstrip).FontSizeSmall) * aspect + InterfaceMetrics.GetCurrent(_filmstrip).SpacingSmall + 4);
        Avalonia.Automation.AutomationProperties.SetControlTypeOverride(entry.Slot, Avalonia.Automation.Peers.AutomationControlType.ListItem);
        entry.Slot.Selection = new FilmstripSelection(_state, _host, slide);
        return entry;
    }

    private SlideTile Build(Slide slide, int index)
    {
        var tile = _tiles.Create(slide, index);
        var frame = tile.Frame;
        frame.Focusable = true;
        frame.IsTabStop = ReferenceEquals(slide, _state.Current);
        frame.FocusAdorner = null;
        frame.GotFocus += (_, _) => frame.Themed(Border.BackgroundProperty, Palette.Keys.Pressed);
        frame.LostFocus += (_, _) => frame.Background = Brushes.Transparent;
        Avalonia.Automation.AutomationProperties.SetName(frame, SlideAccessibleName(slide, index));

        frame.PointerPressed += (_, e) =>
        {
            if (e.GetCurrentPoint(frame).Properties.IsLeftButtonPressed)
                _drag.Begin(slide, e.GetPosition(_filmstrip), _drag.PlatformSlop(e.Pointer.Type));
        };
        frame.PointerMoved += (_, e) =>
        {
            if (_drag.From >= 0) _drag.Track(_filmstrip, e.GetPosition(_filmstrip), _frames);
        };
        frame.PointerCaptureLost += (_, _) => _drag.Cancel();
        frame.PointerReleased += (_, e) =>
        {
            _filmstripHadFocus = e.InitialPressMouseButton != Avalonia.Input.MouseButton.Right;
            if (e.InitialPressMouseButton == Avalonia.Input.MouseButton.Left
                && _drag.Finish(_filmstrip, e.GetPosition(_filmstrip), _frames)) return;
            if (e.InitialPressMouseButton == Avalonia.Input.MouseButton.Right)
            {
                if (!_state.Slides.Marks(slide, _state.Current)) _state.Slides.Collapse(slide);
                if (!ReferenceEquals(slide, _state.Current)) _host.Select(slide);
                _contextMenus.Open("slide", _host.View, () => CurrentThumbnailFrame?.Focus());
                return;
            }
            _state.Slides.Pick(_deck, slide, _state.Slides.PickFor(e.KeyModifiers));
            _host.Select(_state.Slides.Lead(_deck, slide));
        };

        return tile;
    }

    private string SlideAccessibleName(Slide slide, int index)
    {
        var position = _texts.Format("deck.slide.accessibleName", index + 1, _deck.Slides.Count);
        var title = slide.Elements.OfType<TextElement>()
            .FirstOrDefault(element => element.Text.Role is PlaceholderRole.Title)?.Text.PlainText;
        var named = string.IsNullOrWhiteSpace(title) ? position : $"{position}: {title.Trim()}";
        return slide.Hidden ? $"{named} ({_texts["deck.slide.accessibleHidden"]})" : named;
    }
}
