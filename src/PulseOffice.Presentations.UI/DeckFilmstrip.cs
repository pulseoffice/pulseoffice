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
    private readonly PulseOffice.UI.Controls.Services.IContextMenuFactory _contextMenus = contextMenus;

    private readonly SlideListAccessibility _accessibility = new(state, host);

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
        if (_paneTabs is { } tabs)
        {
            tabs.Show(PaneTitles(), tabs.Selected);
            tabs.ListName = _texts["a11y.sections"];
        }

        Avalonia.Automation.AutomationProperties.SetName(_filmstrip, _texts["deck.slides"]);
        _grip?.Rename(_texts["deck.slides.resize"]);
    }

    public Control? Pane => _paneHost.Child;

    public bool FocusPane() =>
        _paneHost.Child is { } pane && (pane.Focus(NavigationMethod.Tab)
            || Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(pane).OfType<TextBox>().FirstOrDefault() is { } box && box.Focus(NavigationMethod.Tab));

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

        new SlideListKeys(_state, _host, slideKeys, new SingleColumnRows(), () => _frames, _host.FocusDocument, () => _filmstripHadFocus = true).Attach(_filmstrip);
        _accessibility.Present(_filmstrip);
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
            Refresh(entry);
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
            if (_currentThumbnailFrame is not { } current) return;
            current.Focus(NavigationMethod.Directional);
            current.BringIntoView();
        });
    }

    private void Refresh(LazySlideTile entry)
    {
        if (entry.Built is { } built) _tiles.Mark(built);
        _accessibility.Name(entry.Slot, entry.Slide);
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
        _accessibility.Present(entry.Slot, slide);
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
        _accessibility.Name(frame, slide);

        Interaction.Attach(frame, slide);

        return tile;
    }

    private SlideTileInteraction? _interaction;

    private SlideTileInteraction Interaction => _interaction ??= CreateInteraction();

    private SlideTileInteraction CreateInteraction()
    {
        var interaction = new SlideTileInteraction(_state, _host, _contextMenus, _drag, () => _filmstrip, () => _frames)
        {
            FocusTarget = () => CurrentThumbnailFrame,
        };
        interaction.Released += (_, button) => _filmstripHadFocus = button != MouseButton.Right;
        return interaction;
    }
}
