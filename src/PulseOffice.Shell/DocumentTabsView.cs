using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;

namespace PulseOffice.Shell;

public sealed class DocumentTabsView : ContentControl, PulseOffice.UI.Controls.Ribbon.IKeyTipRegion, PulseOffice.UI.Controls.Tabs.ITabStripAccess
{
    private PulseOffice.UI.Controls.Tabs.TabStripAutomationPeer? _peer;

    protected override Avalonia.Automation.Peers.AutomationPeer OnCreateAutomationPeer() =>
        _peer = new PulseOffice.UI.Controls.Tabs.TabStripAutomationPeer(this, this);

    int PulseOffice.UI.Controls.Tabs.ITabStripAccess.TabCount => _shown.Count;

    string PulseOffice.UI.Controls.Tabs.ITabStripAccess.TabTitle(int index) => LabelOf(_shown[index].Document);

    bool PulseOffice.UI.Controls.Tabs.ITabStripAccess.IsTabSelected(int index) => ReferenceEquals(_workspace.Active, _shown[index].Document);

    bool PulseOffice.UI.Controls.Tabs.ITabStripAccess.IsTabShown(int index) => index < _shown.Count;

    void PulseOffice.UI.Controls.Tabs.ITabStripAccess.ChooseTab(int index)
    {
        if (index >= 0 && index < _shown.Count) _workspace.Activate(_shown[index].Document);
    }

    Rect? PulseOffice.UI.Controls.Tabs.ITabStripAccess.BoundsOf(int index) =>
        index < _shown.Count && _shown[index].Tab.TranslatePoint(default, this) is { } at ? new Rect(at, _shown[index].Tab.Bounds.Size) : null;

    private readonly IDocumentWorkspace _workspace;
    private readonly StackPanel _tabs;
    private readonly Border _dropIndicator;
    private readonly ScrollViewer _scroller;
    private readonly OverflowStrip _overflow;
    private readonly TabStripDragGeometry _geometry = new();
    private OpenDocument? _dragged;
    private readonly List<(Control Tab, OpenDocument Document)> _shown = [];

    private readonly ITextCatalog _texts;

    public DocumentTabsView(
        IDocumentWorkspace workspace, ITextCatalog texts)
    {
        _workspace = workspace ?? throw new ArgumentNullException(nameof(workspace));
        _texts = texts ?? throw new ArgumentNullException(nameof(texts));

        _tabs = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 1 };
        AutomationProperties.SetName(this, _texts["document.tabs"]);

        this.Themed(BackgroundProperty, Palette.Keys.SurfaceRaised);

        _dropIndicator = new Border
        {
            Width = 2,
            IsVisible = false,
            IsHitTestVisible = false,
            HorizontalAlignment = HorizontalAlignment.Left,
        }.Themed(Border.BackgroundProperty, Palette.Keys.TextPrimary);

        var strip = new Panel();
        strip.Children.Add(_tabs);
        strip.Children.Add(_dropIndicator);

        _overflow = new OverflowStrip(strip, texts["documentTabs.scrollBack"], texts["documentTabs.scrollForward"]);
        _scroller = _overflow.Scroller;
        Content = _overflow;

        this.Sized(DocumentTabsView.HeightProperty, m => m.ControlHeight + 4);
        _workspace.ActiveChanged += (_, _) => Refresh();
        _workspace.ActiveUpdated += (_, _) => Refresh();
        _workspace.DocumentClosed += (_, _) => Refresh();
        _workspace.DocumentOpened += (_, _) => Refresh();
        _workspace.DocumentMoved += (_, _) => Refresh();
        _workspace.DocumentDetached += (_, _) => Refresh();
        AttachedToVisualTree += (_, _) =>
        {
            _texts.LanguageChanged += OnLanguageChanged;
            Refresh();
        };
        DetachedFromVisualTree += (_, _) => _texts.LanguageChanged -= OnLanguageChanged;

        Refresh();
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        AutomationProperties.SetName(this, _texts["document.tabs"]);
        Refresh();
    }

    public event EventHandler<OpenDocument>? CloseRequested;

    public event EventHandler<IReadOnlyList<OpenDocument>>? CloseManyRequested;

    public event EventHandler<OpenDocument>? MoveToNewWindowRequested;

    public event EventHandler<TabTearOffRequest>? TearOffRequested;

    public double ScrollDuringDrag(double viewportX)
    {
        var step = _geometry.ScrollStep(viewportX, _scroller.Viewport.Width);
        if (step == 0) return 0;
        var offset = _scroller.Offset;
        var next = _geometry.ScrolledOffset(offset.X, step, _scroller.Extent.Width, _scroller.Viewport.Width);
        if (next == offset.X) return 0;
        _scroller.Offset = new Vector(next, offset.Y);
        return next - offset.X;
    }

    public bool ReleaseDrag(OpenDocument document, Point inView, PixelPoint onScreen)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (document.IsLoading || !_geometry.IsTornOff(inView, Bounds.Size) || TearOffRequested is null) return false;
        HideDropIndicator();
        TearOffRequested.Invoke(this, new TabTearOffRequest(document, onScreen));
        return true;
    }

    private OpenDocument? _pressed;

    public int DropIndicatorIndex { get; private set; } = -1;

    public int ShowDropIndicator(OpenDocument document, double x)
    {
        ArgumentNullException.ThrowIfNull(document);
        var target = TabIndexAt(x);
        var from = _shown.FindIndex(entry => ReferenceEquals(entry.Document, document));
        if (target < 0 || target == from)
        {
            HideDropIndicator();
            return -1;
        }

        var bounds = _shown[target].Tab.Bounds;
        _dropIndicator.Margin = new Thickness((target > from ? bounds.Right : bounds.Left) - 1, 0, 0, 0);
        _dropIndicator.IsVisible = true;
        DropIndicatorIndex = target;
        return target;
    }

    public void HideDropIndicator()
    {
        _dropIndicator.IsVisible = false;
        DropIndicatorIndex = -1;
    }

    public void Drop(OpenDocument document, double x)
    {
        ArgumentNullException.ThrowIfNull(document);
        HideDropIndicator();
        var target = TabIndexAt(x);
        if (target >= 0) _workspace.Move(document, target);
        _workspace.Activate(document);
    }

    public int TabIndexAtScreen(PixelPoint screenPoint) =>
        TabIndexAt(_geometry.ContentX(_scroller.PointToClient(screenPoint).X, _scroller.Offset.X));

    public int TabIndexAt(double x)
    {
        for (var index = 0; index < _shown.Count; index++)
        {
            var bounds = _shown[index].Tab.Bounds;
            if (x >= bounds.Left && x < bounds.Right) return index;
        }

        return -1;
    }

    private bool _refreshAfterDrag;

    public void Refresh()
    {
        if (_dragged is not null)
        {
            _refreshAfterDrag = true;
            return;
        }
        _refreshAfterDrag = false;
        var state = StripState();
        if (state.SequenceEqual(_builtState) && _builtLanguage == _texts.Language) return;
        _builtState = state;
        _builtLanguage = _texts.Language;
        _tabs.Children.Clear();
        _shown.Clear();

        foreach (var document in _workspace.Documents)
        {
            var tab = BuildTab(document);
            _shown.Add((tab, document));
            _tabs.Children.Add(tab);
            if (ReferenceEquals(_workspace.Active, document)) RevealWhenPlaced(tab);
        }
        _peer?.Refresh();
    }

    private List<(OpenDocument Document, string Label, string Title, string? Path, bool Active)> StripState() =>
        [.. _workspace.Documents.Select(document => (document, LabelOf(document), document.Title, document.Path, ReferenceEquals(_workspace.Active, document)))];

    private List<(OpenDocument Document, string Label, string Title, string? Path, bool Active)> _builtState = [];
    private UiLanguage? _builtLanguage;

    private void RevealWhenPlaced(Control tab)
    {
        void Placed(object? sender, EventArgs e)
        {
            tab.LayoutUpdated -= Placed;
            _overflow.Reveal(tab);
        }
        tab.LayoutUpdated += Placed;
    }

    public IReadOnlyList<PulseOffice.UI.Controls.Ribbon.KeyTipTarget> KeyTipTargets()
    {
        if (!IsEffectivelyVisible || _shown.Count < 2) return [];
        return [.. _shown
            .Where(entry => entry.Tab.IsEffectivelyVisible)
            .Select(entry =>
            {
                var document = entry.Document;
                return new PulseOffice.UI.Controls.Ribbon.KeyTipTarget(LabelOf(document), entry.Tab, new Rect(entry.Tab.Bounds.Size),
                    () => _workspace.Activate(document));
            })];
    }

    private string LabelOf(OpenDocument document)
    {
        var shared = _workspace.Documents.Any(other => !ReferenceEquals(other, document)
            && string.Equals(other.Title, document.Title, StringComparison.CurrentCultureIgnoreCase));
        if (!shared || string.IsNullOrEmpty(document.Path)) return document.DisplayName;

        var named = document.Title + System.IO.Path.GetExtension(document.Path);
        return document.IsModified ? named + " •" : named;
    }

    private Control BuildTab(OpenDocument document)
    {
        var isActive = ReferenceEquals(_workspace.Active, document);
        var accent = Color.Parse(document.Module == ModuleKind.Shell
            ? DesignTokens.ShellAccent
            : ModuleIdentity.For(document.Module).AccentHex);

        var label = new TextBlock
        {
            Text = LabelOf(document),
            FontWeight = isActive ? FontWeight.SemiBold : FontWeight.Normal,
            VerticalAlignment = VerticalAlignment.Center,
        }.Sized(TextBlock.FontSizeProperty, m => m.FontSize).Themed(
            TextBlock.ForegroundProperty,
            isActive ? Palette.Keys.TextPrimary : Palette.Keys.TextSecondary);

        var close = new Button
        {
            Content = new IconView(InterfaceGlyphs.Close, m => m.IconSize - 6),
            Classes = { "dialogClose" },
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        }
            .Sized(Button.WidthProperty, m => m.IconSize + 2)
            .Sized(Button.HeightProperty, m => m.IconSize + 2);

        close.Click += (_, _) => CloseRequested?.Invoke(this, document);
        ToolTip.SetTip(close, _texts["document.close"]);
        AutomationProperties.SetName(close, _texts.Format("document.closeNamed", document.Title));

        var content = new StackPanel
        {
            Orientation = Orientation.Horizontal,
        }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);

        if (!string.IsNullOrEmpty(document.Path)) ToolTip.SetTip(label, _texts.Isolated(document.Path));
        content.Children.Add(label);
        content.Children.Add(close);

        var tab = new Border
        {
            Child = content,

            BorderThickness = new Thickness(0, 2, 0, 0),
            BorderBrush = isActive ? new SolidColorBrush(accent) : Brushes.Transparent,
            Background = isActive
                ? new SolidColorBrush(accent, DesignTokens.SubtleAccentOpacity)
                : Brushes.Transparent,
        }.Sized(Border.PaddingProperty, m => new Thickness(m.SpacingMedium, 2));

        tab.ContextMenu = TabMenu(document);
        tab.PointerPressed += (_, e) =>
        {
            if (e.Source is Button) return;
            if (e.GetCurrentPoint(tab).Properties.IsMiddleButtonPressed)
            {
                CloseRequested?.Invoke(this, document);
                e.Handled = true;
                return;
            }

            if (!e.GetCurrentPoint(tab).Properties.IsLeftButtonPressed) return;
            _dragged = document;
            if (ReferenceEquals(_workspace.Active, document)) return;
            _pressed = document;
        };
        tab.PointerMoved += (_, e) =>
        {
            if (!ReferenceEquals(_dragged, document) || !e.GetCurrentPoint(tab).Properties.IsLeftButtonPressed) return;
            ScrollDuringDrag(e.GetPosition(_scroller).X);
            if (_geometry.IsTornOff(e.GetPosition(this), Bounds.Size)) HideDropIndicator();
            else ShowDropIndicator(document, e.GetPosition(_tabs).X);
        };
        tab.PointerReleased += (_, e) =>
        {
            if (e.InitialPressMouseButton != Avalonia.Input.MouseButton.Left || e.Source is Button) return;
            _pressed = null;
            EndDrag();
            var screen = this.PointToScreen(e.GetPosition(this));
            if (ReleaseDrag(document, e.GetPosition(this), screen)) return;
            Drop(document, e.GetPosition(_tabs).X);
        };
        tab.PointerCaptureLost += (_, _) =>
        {
            if (ReferenceEquals(_pressed, document)) _workspace.Activate(document);
            _pressed = null;
            EndDrag();
            HideDropIndicator();
        };

        return tab;
    }

    private void EndDrag()
    {
        _dragged = null;
        if (_refreshAfterDrag) Avalonia.Threading.Dispatcher.UIThread.Post(Refresh);
    }

    private ContextMenu TabMenu(OpenDocument document)
    {
        var documents = _workspace.Documents.ToList();
        var index = documents.IndexOf(document);
        var others = documents.Where(other => !ReferenceEquals(other, document)).ToList();
        var right = documents.Skip(index + 1).ToList();

        MenuItem Item(string key, bool enabled, Action run)
        {
            var item = new MenuItem { Header = _texts[key], IsEnabled = enabled };
            item.Click += (_, _) => run();
            return item;
        }

        return new ContextMenu
        {
            ItemsSource = new Control[]
            {
                Item("document.close", true, () => CloseRequested?.Invoke(this, document)),
                Item("documentTab.closeOthers", others.Count > 0, () => CloseManyRequested?.Invoke(this, others)),
                Item("documentTab.closeToTheRight", right.Count > 0, () => CloseManyRequested?.Invoke(this, right)),
                new Separator(),
                Item("command.shell.window.moveToNewWindow.title", others.Count > 0 && !document.IsLoading,
                    () => MoveToNewWindowRequested?.Invoke(this, document)),
            },
        };
    }
}

public sealed record TabTearOffRequest(OpenDocument Document, PixelPoint ScreenPoint);
