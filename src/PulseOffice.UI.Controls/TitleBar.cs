using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Chrome;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using PulseOffice.Localization;
using PulseOffice.Platform;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls;

public sealed class TitleBar : ContentControl
{
    private readonly IWindowChrome _chrome;
    private readonly ITextCatalog _texts;

    public TitleBar(IWindowChrome chrome, ITextCatalog texts)
    {
        _chrome = chrome ?? throw new ArgumentNullException(nameof(chrome));
        _texts = texts ?? throw new ArgumentNullException(nameof(texts));

        this.Sized(TitleBar.HeightProperty, m => m.TitleBarHeight);
        Build();
    }

    public Panel MenuHost { get; } = new StackPanel { Orientation = Orientation.Horizontal };

    public Panel CenterHost { get; } = new StackPanel
    {
        Orientation = Orientation.Horizontal,
        HorizontalAlignment = HorizontalAlignment.Center,
    };

    public Panel TitleHost { get; } = new StackPanel
    {
        Orientation = Orientation.Horizontal,
        VerticalAlignment = VerticalAlignment.Center,
    };

    public Button? CommandSearch { get; private set; }

    public HeaderBand FreeBand =>
        CenterHost.TranslatePoint(new Point(CenterHost.Bounds.Width, 0), this) is { } from && _centerSlot.TranslatePoint(new Point(_centerSlot.Bounds.Width, 0), this) is { } to
            ? new HeaderBand(from.X, to.X)
            : HeaderBand.None;

    public void ShowSearchGesture(string gesture)
    {
        if (_searchGesture is null) return;
        if (_searchGesture.Text == gesture) return;
        _searchGesture.Text = gesture;
        FitSearch(_centerSlot.Bounds.Width);
    }

    public void UseCommandSearch(IconGeometry? icon, string textKey, string gesture, Action open)
    {
        ArgumentNullException.ThrowIfNull(open);

        var content = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center,
        }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);

        if (icon is { } geometry)
            content.Children.Add(new IconView(geometry, m => m.IconSize - 2)
            {
                VerticalAlignment = VerticalAlignment.Center,
            }.Themed(IconView.ForegroundProperty, Palette.Keys.TextSecondary));

        _searchLabel = new TextBlock
        {
            VerticalAlignment = VerticalAlignment.Center,
        }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);
        _searchKey = textKey;
        content.Children.Add(_searchLabel);

        _searchGesture = new TextBlock
        {
            Text = gesture,
            VerticalAlignment = VerticalAlignment.Center,
        }
            .Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall)
            .Sized(TextBlock.MarginProperty, m => new Thickness(m.SpacingSmall, 0, 0, 0))
            .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextDisabled)
            .HoldsCode();
        content.Children.Add(_searchGesture);

        var button = new Button
        {
            Content = content,
            BorderThickness = new Thickness(1),
            MinWidth = 0,
            Focusable = false,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand),
        }
            .Sized(Button.PaddingProperty, m => new Thickness(m.SpacingMedium, 2))
            .Sized(Button.CornerRadiusProperty, m => new CornerRadius(m.RadiusSoft));

        button.Themed(BackgroundProperty, Palette.Keys.Surface);
        button.Themed(BorderBrushProperty, Palette.Keys.Border);

        button.Click += (_, _) => open();

        WindowDecorationProperties.SetElementRole(button, WindowDecorationsElementRole.User);
        CommandSearch = button;
        ShowSearchText();
        FitSearch(_centerSlot.Bounds.Width);

        CenterHost.Children.Clear();
        CenterHost.Children.Add(TitleHost);
        CenterHost.Children.Add(button);
    }

    private const double SearchFullWidth = 460;

    private const double SearchLabelWidth = 300;

    private const double SearchIconWidth = 48;

    private readonly Border _centerSlot = new() { ClipToBounds = true };

    private TextBlock? _searchGesture;

    private void Build()
    {
        var bar = new DockPanel
        {
            LastChildFill = true,
            Margin = new Thickness(_chrome.LeadingInset, 0, _chrome.TrailingInset, 0),
        }.KeepsLeftToRight();

        if (_chrome.DrawsCaptionButtons)
        {
            var captions = new CaptionButtons(_texts);
            DockPanel.SetDock(captions, Dock.Right);
            bar.Children.Add(captions);
        }

        var flowing = new DockPanel { LastChildFill = true }.FollowsInterface();
        MenuHost.ClipToBounds = true;
        DockPanel.SetDock(MenuHost, Dock.Left);
        flowing.Children.Add(MenuHost);

        CenterHost.Children.Add(TitleHost);
        _centerSlot.Child = CenterHost;
        _centerSlot.SizeChanged += (_, e) => FitSearch(e.NewSize.Width);
        flowing.Children.Add(_centerSlot);
        bar.Children.Add(flowing);

        Content = new Panel { Children = { bar } }.KeepsLeftToRight();
        Background = Brushes.Transparent;

        WindowDecorationProperties.SetElementRole(this, _chrome.MoveDragTakesPointer ? WindowDecorationsElementRole.User : WindowDecorationsElementRole.TitleBar);
        WindowDecorationProperties.SetElementRole(MenuHost, WindowDecorationsElementRole.User);

        PointerPressed += OnPointerPressed;
        PointerMoved += OnPointerMoved;
        PointerReleased += (_, _) => _pendingMove = null;
        PointerCaptureLost += (_, _) => _pendingMove = null;
        AttachedToVisualTree += (_, _) => _texts.LanguageChanged += OnLanguageChanged;
        DetachedFromVisualTree += (_, _) => _texts.LanguageChanged -= OnLanguageChanged;
        DoubleTapped += OnDoubleTapped;
    }

    private TextBlock? _searchLabel;

    private void FitSearch(double width)
    {
        if (CommandSearch is null) return;
        if (_searchGesture is not null) _searchGesture.IsVisible = width >= SearchFullWidth && _searchGesture.Text is { Length: > 0 };
        if (_searchLabel is not null) _searchLabel.IsVisible = width >= SearchLabelWidth;
        CommandSearch.IsVisible = width >= SearchIconWidth;
        TitleHost.IsVisible = width >= SearchFullWidth;
    }

    private string? _searchKey;

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        ShowSearchText();
    }

    private void ShowSearchText()
    {
        if (_searchLabel is null || _searchKey is null || CommandSearch is null) return;
        _searchLabel.Text = _texts[_searchKey];
        Avalonia.Automation.AutomationProperties.SetName(CommandSearch, _texts[_searchKey]);
    }


    private Window? Window => TopLevel.GetTopLevel(this) as Window;


    private void ToggleMaximize()
    {
        if (Window is not { } window) return;
        window.WindowState = window.WindowState == WindowState.Maximized
            ? WindowState.Normal
            : WindowState.Maximized;
    }

    private void OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        if (Interactive(e.Source)) return;

        if (!_chrome.MoveDragTakesPointer)
        {
            BeginMove(e);
            return;
        }

        _pendingMove = e.ClickCount == 1 ? e : null;
        _pressedAt = e.GetPosition(this);
    }

    private const double MoveThreshold = 4;

    private PointerPressedEventArgs? _pendingMove;

    private Point _pressedAt;

    private void OnPointerMoved(object? sender, PointerEventArgs e)
    {
        if (_pendingMove is not { } pressed) return;
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            _pendingMove = null;
            return;
        }

        var travelled = e.GetPosition(this) - _pressedAt;
        if (Math.Abs(travelled.X) < MoveThreshold && Math.Abs(travelled.Y) < MoveThreshold) return;
        _pendingMove = null;
        BeginMove(pressed);
    }

    private void BeginMove(PointerPressedEventArgs e)
    {
        if (Window is not { } window) return;
        MoveDragStarting?.Invoke(this, EventArgs.Empty);
        window.BeginMoveDrag(e);
    }

    public event EventHandler? MoveDragStarting;

    private void OnDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (Interactive(e.Source)) return;
        ToggleMaximize();
    }

    private bool Interactive(object? source)
    {
        for (var element = source as Visual; element is not null && !ReferenceEquals(element, this); element = element.GetVisualParent())
        {
            if (element is Button or MenuItem or Menu) return true;
            if (WindowDecorationProperties.GetElementRole(element) is not (WindowDecorationsElementRole.None or WindowDecorationsElementRole.TitleBar))
                return true;
        }
        return false;
    }
}
