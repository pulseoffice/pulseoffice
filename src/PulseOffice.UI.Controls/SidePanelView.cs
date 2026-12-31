using Avalonia.LogicalTree;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Tabs;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls;

public sealed record SidePanelPage(string Key, Func<Control> Build);

public interface ISidePanelHost
{
    bool IsOpen { get; }

    IReadOnlyList<string> Pages { get; }

    void Register(SidePanelPage page);

    void Unregister(string key);

    void Show(string key);

    void Toggle();

    void Close();

    event EventHandler? Changed;
}

public sealed class SidePanelView : UserControl, ISidePanelHost
{
    public const double StandardWidth = 280;

    public const double NarrowestWidth = 220;

    public const double WidestWidth = 560;

    private double _width = StandardWidth;

    private readonly ITextCatalog _texts;
    private readonly IIconCatalog? _icons;
    private readonly List<SidePanelPage> _pages = [];
    private readonly PageTabStrip _tabs;
    private readonly Border _body = new();
    private readonly TextBlock _title = new();

    private string? _current;

    private WeakReference<IInputElement>? _returnFocus;

    private readonly Button _close;
    private readonly Panels.PaneGrip _grip;

    public SidePanelView(ITextCatalog texts, IIconCatalog? icons = null)
    {
        _icons = icons;
        _texts = texts ?? throw new ArgumentNullException(nameof(texts));

        _tabs = new PageTabStrip { ListName = texts["a11y.sections"] };
        _tabs.SelectionChanged += (_, index) =>
        {
            if (index >= 0 && index < _pages.Count && _pages[index].Key != _current) Show(_pages[index].Key);
        };

        _title.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall);
        _title.FontWeight = FontWeight.SemiBold;
        _title.TextWrapping = TextWrapping.Wrap;
        _title.VerticalAlignment = VerticalAlignment.Center;
        _title.Themed(TextBlock.ForegroundProperty, Palette.Keys.TextPrimary);

        var header = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
        }.Sized(Grid.MarginProperty, m => new Thickness(m.SpacingMedium, m.SpacingSmall));

        var close = new Button
        {
            Content = new IconView(InterfaceGlyphs.Close, m => m.IconSize - 4),
            Classes = { "dialogClose" },
            VerticalAlignment = VerticalAlignment.Center,
        }
            .Sized(Button.WidthProperty, m => m.ControlHeight - 2)
            .Sized(Button.HeightProperty, m => m.ControlHeight - 2);
        close.Click += (_, _) => Close();
        _close = close;

        Grid.SetColumn(_title, 0);
        Grid.SetColumn(close, 1);

        header.Children.Add(_title);
        header.Children.Add(close);

        var layout = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,*") };

        Grid.SetRow(header, 0);
        Grid.SetRow(_tabs, 1);
        Grid.SetRow(_body, 2);

        _tabs.Sized(PageTabStrip.MarginProperty, m => new Thickness(m.SpacingMedium, 0, m.SpacingMedium, m.SpacingSmall));
        _body.Sized(Border.MarginProperty, m => new Thickness(m.SpacingMedium, 0, m.SpacingMedium, m.SpacingMedium));

        layout.Children.Add(header);
        layout.Children.Add(_tabs);
        layout.Children.Add(_body);

        _grip = new Panels.PaneGrip(_texts["panel.resize"], () => -_width, width => PanelWidth = -width, () => WidthSettled?.Invoke(this, EventArgs.Empty));
        var framed = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
        Grid.SetColumn(layout, 1);
        framed.Children.Add(_grip);
        framed.Children.Add(layout);
        Follow();
        IsVisible = false;
        Styles.Add(new Avalonia.Styling.Style(selector => Avalonia.Styling.Selectors.OfType<ComboBox>(selector)) { Setters = { new Avalonia.Styling.Setter(MinWidthProperty, 0d) } });
        Styles.Add(new Avalonia.Styling.Style(selector => Avalonia.Styling.Selectors.OfType<NumericUpDown>(selector)) { Setters = { new Avalonia.Styling.Setter(MinWidthProperty, 0d) } });

        Content = framed;

        this.Themed(BackgroundProperty, Palette.Keys.SurfaceRaised);
        Avalonia.Automation.AutomationProperties.SetName(_close, _texts["titlebar.close"]);
        Avalonia.Automation.AutomationProperties.SetControlTypeOverride(this, Avalonia.Automation.Peers.AutomationControlType.Pane);

        KeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape || e.KeyModifiers != KeyModifiers.None || !IsVisible) return;
            Close();
            e.Handled = true;
        };

        AttachedToVisualTree += (_, _) => _texts.LanguageChanged += OnLanguageChanged;
        DetachedFromVisualTree += (_, _) => _texts.LanguageChanged -= OnLanguageChanged;
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        Avalonia.Automation.AutomationProperties.SetName(_close, _texts["titlebar.close"]);
        _grip.Rename(_texts["panel.resize"]);
        _tabs.ListName = _texts["a11y.sections"];
        if (IsVisible && _current is { } current) Show(current);
        else RebuildTabs();
    }

    public bool IsOpen => IsVisible;

    public event EventHandler? WidthSettled;

    public double PanelWidth
    {
        get => _width;
        set
        {
            var width = Math.Clamp(Math.Round(value), NarrowestWidth, WidestWidth);
            if (width == _width) return;
            _width = width;
            Follow();
        }
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == InterfaceMetrics.CurrentProperty) Follow();
    }

    private void Follow() => Width = _width * InterfaceMetrics.GetCurrent(this).DialogScale;

    public IReadOnlyList<string> Pages => [.. _pages.Select(page => page.Key)];

    public event EventHandler? Changed;

    public void Register(SidePanelPage page)
    {
        ArgumentNullException.ThrowIfNull(page);

        _pages.RemoveAll(known => known.Key == page.Key);
        _pages.Add(page);

        RebuildTabs();
    }

    public void Unregister(string key)
    {
        _pages.RemoveAll(page => page.Key == key);

        if (_current == key)
        {
            _current = null;
            if (IsVisible)
            {
                Close();
                RebuildTabs();
                return;
            }
        }

        RebuildTabs();
    }

    public void Show(string key)
    {
        if (_pages.FirstOrDefault(page => page.Key == key) is not { } page) return;

        if (!IsVisible && Focused() is { } before && !Contains(before)) _returnFocus = new WeakReference<IInputElement>(before);
        _current = key;
        var title = _texts[$"panel.{key}.title"];
        var content = page.Build();
        _title.Text = title;
        Avalonia.Automation.AutomationProperties.SetName(this, title);
        foreach (var list in content.GetSelfAndLogicalDescendants().OfType<ListBox>().Where(list => string.IsNullOrEmpty(Avalonia.Automation.AutomationProperties.GetName(list))))
            Avalonia.Automation.AutomationProperties.SetName(list, title);
        _body.Child = Scrolling(content);

        IsVisible = true;

        RebuildTabs();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Toggle()
    {
        if (IsVisible)
        {
            Close();
            return;
        }

        Show(_current ?? _pages.FirstOrDefault()?.Key ?? string.Empty);
    }

    public void Close()
    {
        var focusInside = Focused() is not { } focused || Contains(focused);
        IsVisible = false;
        _body.Child = null;
        if (focusInside && _returnFocus is not null && _returnFocus.TryGetTarget(out var back) && back is Visual returning && TopLevel.GetTopLevel(returning) is not null && back.IsEffectivelyVisible) back.Focus();
        _returnFocus = null;

        Changed?.Invoke(this, EventArgs.Empty);
    }

    private static Control Scrolling(Control page)
    {
        var viewer = new ScrollViewer
        {
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
        };
        viewer.Content = new Panels.ViewportFill(viewer, page);
        return viewer;
    }

    private IInputElement? Focused() => TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();

    private bool Contains(IInputElement element) => element is Visual visual && (ReferenceEquals(visual, this) || this.IsVisualAncestorOf(visual));

    private void RebuildTabs()
    {
        _tabs.IsVisible = _pages.Count > 1;
        var selected = _pages.FindIndex(page => page.Key == _current);
        _tabs.Show([.. _pages.Select(page => _texts[$"panel.{page.Key}.title"])], Math.Max(0, selected),
            [.. _pages.Select(page => _icons?.Find($"panel.page.{page.Key}") ?? _icons?.Find("panel.page.generic"))]);
    }
}
