using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using PulseOffice.Settings;
using PulseOffice.Settings.Navigation;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Settings;

public sealed record SettingsViewServices(
    ISettingsService Settings,
    ISettingsNavigator Navigator,
    ISettingStates States,
    ISettingEditorFactory Editors,
    IIconCatalog Icons,
    ITextCatalog Texts,
    ISettingsPageTitles PageTitles,
    ISettingsViewMemory Memory);

public interface ISettingsViewMemory
{
    bool ShowsAdvanced { get; set; }
}

public sealed class SettingsViewMemory : ISettingsViewMemory
{
    public bool ShowsAdvanced { get; set; }
}

public sealed class SettingsView : UserControl, IDialogContent, IDialogFooterOwner, IDialogInitialFocus
{
    private const double NavigationWidth = 236;

    private readonly SettingsViewServices _services;
    private DialogChrome? _chrome;
    private readonly TextBox _search = new();
    private readonly StackPanel _navigation = new() { Spacing = 2 };
    private readonly StackPanel _content = new();
    private readonly ScrollViewer _scroll = new();
    private readonly SwitchToggle _advanced = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _advancedLabel = new();
    private readonly Control _advancedRow;
    private readonly Dictionary<string, SettingRow> _rows = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Control> _anchors = new(StringComparer.Ordinal);
    private readonly Button _resetAll;
    private readonly TwoStepConfirmation _resetConfirmation = new();
    private readonly Button _done;

    private IReadOnlyList<SettingsPage> _pages = [];
    private string? _pageId;
    private readonly string? _revealed;

    public SettingsView(SettingsViewServices services, string? initialPage = null, string? initialSetting = null)
    {
        _services = services ?? throw new ArgumentNullException(nameof(services));
        var target = initialSetting is null ? null : services.Settings.Definitions.FirstOrDefault(definition => definition.Key == initialSetting);
        _pageId = target is null ? initialPage : SettingCategoryPath.Of(target).Page;
        _advanced.IsOn = target is { IsAdvanced: true } || services.Memory.ShowsAdvanced;
        _revealed = target?.Key;

        _search.TextChanged += (_, _) => Rebuild();
        _advanced.Toggled += (_, _) =>
        {
            services.Memory.ShowsAdvanced = _advanced.IsOn;
            Rebuild();
        };
        _advancedRow = AdvancedRow();

        Footer = new DialogFooter()
            .WithAction(Texts["settings.resetAll"], ResetAll, out _resetAll)
            .WithAction(Texts["settings.done"], () => Completed?.Invoke(this, null), out _done, primary: true);

        Content = Layout();
        Translate();
        Rebuild();

        AttachedToVisualTree += (_, _) =>
        {
            Texts.LanguageChanged += OnLanguageChanged;
            _services.Settings.Changed += OnSettingChanged;
            if (target is not null) Dispatcher.UIThread.Post(() => Reveal(target.Key), DispatcherPriority.Loaded);
        };
        DetachedFromVisualTree += (_, _) =>
        {
            Texts.LanguageChanged -= OnLanguageChanged;
            _services.Settings.Changed -= OnSettingChanged;
        };
    }

    public event EventHandler<object?>? Completed;

    public Avalonia.Input.InputElement? InitialFocus =>
        _revealed is not null && _rows.TryGetValue(_revealed, out var row) && row.Field is { } chosen ? chosen : _search;

    public Control? Footer { get; }

    private ITextCatalog Texts => _services.Texts;

    private bool Searching => !string.IsNullOrWhiteSpace(_search.Text);

    private Control Layout()
    {
        var sidebar = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto") }.Sized(Grid.WidthProperty, m => NavigationWidth * m.DialogScale);
        var searchBox = SearchBox();
        Avalonia.Input.KeyboardNavigation.SetTabNavigation(_navigation, Avalonia.Input.KeyboardNavigationMode.Once);
        _navigation.KeyDown += OnNavigationKey;
        var navigation = new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = _navigation,
        }.Sized(ScrollViewer.MarginProperty, m => new Thickness(0, m.SpacingMedium, 0, 0));

        Grid.SetRow(navigation, 1);
        Grid.SetRow(_advancedRow, 2);
        sidebar.Children.Add(searchBox);
        sidebar.Children.Add(navigation);
        sidebar.Children.Add(_advancedRow);

        var divider = new Border { Width = 1 }.Sized(Border.MarginProperty, m => new Thickness(m.SpacingLarge, 0, 0, 0))
            .Themed(Border.BackgroundProperty, Palette.Keys.Border);

        _scroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
        _scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        _scroll.Content = _content;
        _content.Sized(StackPanel.MarginProperty, m => new Thickness(m.SpacingLarge + 4, 0, m.SpacingLarge + 6, m.SpacingLarge));

        var layout = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,Auto,*") };
        Grid.SetColumn(divider, 1);
        Grid.SetColumn(_scroll, 2);
        layout.Children.Add(sidebar);
        layout.Children.Add(divider);
        layout.Children.Add(_scroll);

        return new PulseOffice.UI.Controls.Dialogs.PreferredHeight(layout, 460);
    }

    private Control SearchBox()
    {
        _search.VerticalContentAlignment = VerticalAlignment.Center;
        if (_services.Icons.Find("ui.search") is { } geometry)
            _search.InnerLeftContent = new Border
            {
                IsHitTestVisible = false,
                VerticalAlignment = VerticalAlignment.Center,
                Child = new IconView(geometry, m => m.IconSize - 2).Themed(IconView.ForegroundProperty, Palette.Keys.TextSecondary),
            }.Sized(Border.PaddingProperty, m => new Thickness(m.SpacingSmall + 2, 0, m.SpacingSmall / 2, 0));
        return _search;
    }

    private Control AdvancedRow()
    {
        _advancedLabel.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall + 0.5);
        _advancedLabel.VerticalAlignment = VerticalAlignment.Center;
        _advancedLabel.TextWrapping = TextWrapping.Wrap;
        _advancedLabel.Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") }.Sized(Grid.ColumnSpacingProperty, m => m.SpacingSmall);
        Grid.SetColumn(_advanced, 1);
        grid.Children.Add(_advancedLabel);
        grid.Children.Add(_advanced);

        return new Border
        {
            BorderThickness = new Thickness(0, 1, 0, 0),
            Child = grid,
            IsVisible = _services.Navigator.HasAdvanced,
        }
            .Sized(Border.PaddingProperty, m => new Thickness(m.SpacingSmall, m.SpacingMedium, m.SpacingSmall, 0))
            .Sized(Border.MarginProperty, m => new Thickness(0, m.SpacingSmall, 0, 0))
            .Themed(Border.BorderBrushProperty, Palette.Keys.Border);
    }

    private void Translate()
    {
        _search.PlaceholderText = Texts["settings.search"];
        Avalonia.Automation.AutomationProperties.SetName(_search, Texts["settings.search"]);
        Avalonia.Automation.AutomationProperties.SetName(_advanced, Texts["settings.advanced"]);
        _advancedLabel.Text = Texts["settings.advanced"];
        _resetAll.Content = Texts[_resetConfirmation.IsArmed ? "settings.resetAll.confirm" : "settings.resetAll"];
        _done.Content = Texts["settings.done"];
        ToolTip.SetTip(_resetAll, Texts["settings.resetAll.description"]);
    }

    private void OnLanguageChanged(object? sender, EventArgs e) => Dispatcher.UIThread.Post(() =>
    {
        Translate();
        Rebuild();
    });

    private void OnSettingChanged(object? sender, SettingChangedEventArgs e) => Dispatcher.UIThread.Post(() =>
    {
        if (_rows.TryGetValue(e.Key, out var row)) row.Refresh();
        UpdateResetAll();
    });

    private void Rebuild()
    {
        if (_resetConfirmation.IsArmed)
        {
            _resetConfirmation.Disarm();
            Translate();
        }

        _pages = _services.Navigator.Pages(new SettingsQuery(_search.Text ?? string.Empty, _advanced.IsOn));

        if (_pageId is null || _pages.All(page => page.Id != _pageId))
            _pageId = _pages.FirstOrDefault()?.Id;

        BuildNavigation();
        BuildContent();
        UpdateResetAll();
    }

    private void BuildNavigation()
    {
        _navigation.Children.Clear();

        var moduleCaption = false;
        foreach (var page in _pages)
        {
            if (page.IsModule && !moduleCaption)
            {
                _navigation.Children.Add(Caption(Texts["settings.modules"], m => new Thickness(m.SpacingSmall, m.SpacingMedium, 0, 2)));
                moduleCaption = true;
            }

            var item = NavigationItem(page);
            _navigation.Children.Add(item);
            if (page.Id == _pageId) Avalonia.Input.KeyboardNavigation.SetTabOnceActiveElement(_navigation, item);
        }
    }

    private void OnNavigationKey(object? sender, Avalonia.Input.KeyEventArgs e)
    {
        var step = e.Key switch
        {
            Avalonia.Input.Key.Down => 1,
            Avalonia.Input.Key.Up => -1,
            _ => 0,
        };
        if (step == 0 || _pages.Count == 0) return;
        var index = _pages.ToList().FindIndex(page => page.Id == _pageId);
        var next = Math.Clamp(index + step, 0, _pages.Count - 1);
        e.Handled = true;
        if (next == index) return;
        Select(_pages[next].Id);
        if (_navigation.Children.OfType<Button>().FirstOrDefault(button => button.Classes.Contains("selected")) is not { } chosen) return;
        chosen.Focus(Avalonia.Input.NavigationMethod.Directional);
        _navigation.UpdateLayout();
        chosen.BringIntoView();
    }

    private Button NavigationItem(SettingsPage page)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto") }.Sized(Grid.ColumnSpacingProperty, m => m.SpacingSmall + 2);
        var icon = Icon(page, 16);
        var title = new TextBlock
        {
            Text = Title(page),
            VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
            MaxLines = 2,
            TextTrimming = TextTrimming.CharacterEllipsis,
        }.Sized(TextBlock.FontSizeProperty, m => m.FontSize + 0.5);

        Grid.SetColumn(title, 1);
        grid.Children.Add(icon);
        grid.Children.Add(title);

        if (Searching)
        {
            var count = new TextBlock
            {
                Text = page.Count.ToString(System.Globalization.CultureInfo.CurrentCulture),
                VerticalAlignment = VerticalAlignment.Center,
            }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);
            Grid.SetColumn(count, 2);
            grid.Children.Add(count);
        }

        var button = new Choices.ChoiceButton
        {
            IsChosen = page.Id == _pageId,
            Content = grid,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
        }.Sized(Button.PaddingProperty, m => new Thickness(m.SpacingSmall + 2, (m.ControlHeight - 12) / 2));

        button.Classes.Add("settingsNav");
        if (page.Id == _pageId) button.Classes.Add("selected");
        button.Click += (_, _) => Select(page.Id);

        return button;
    }

    private void Reveal(string key)
    {
        if (!_rows.TryGetValue(key, out var row)) return;
        row.View.BringIntoView();
    }

    private void Select(string pageId)
    {
        _pageId = pageId;

        if (Searching && _anchors.TryGetValue(pageId, out var anchor))
        {
            BuildNavigation();
            anchor.BringIntoView();
            return;
        }

        BuildNavigation();
        BuildContent();
        _scroll.Offset = default;
    }

    private void BuildContent()
    {
        _content.Children.Clear();
        _rows.Clear();
        _anchors.Clear();

        if (_pages.Count == 0)
        {
            _content.Children.Add(Empty());
            return;
        }

        var shown = Searching ? _pages : _pages.Where(page => page.Id == _pageId);

        foreach (var page in shown)
        {
            var header = PageHeader(page);
            _anchors[page.Id] = header;
            _content.Children.Add(header);

            foreach (var section in page.Sections)
                _content.Children.Add(Section(section));
        }
    }

    private Control PageHeader(SettingsPage page)
    {
        var stack = new StackPanel
        {
            Orientation = Orientation.Horizontal,
        }
            .Sized(StackPanel.SpacingProperty, m => m.SpacingSmall + 2)
            .Sized(StackPanel.MarginProperty, m => new Thickness(0, _content.Children.Count == 0 ? 2 : m.SpacingLarge * 1.5, 0, m.SpacingSmall));

        stack.Children.Add(Icon(page, 20));
        stack.Children.Add(new TextBlock
        {
            Text = Title(page),
            FontWeight = FontWeight.SemiBold,
            VerticalAlignment = VerticalAlignment.Center,
        }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeHeading + 2).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextPrimary));

        return stack;
    }

    private Control Section(SettingsSection section)
    {
        var stack = new StackPanel().Sized(StackPanel.MarginProperty, m => new Thickness(0, m.SpacingMedium, 0, 0));

        if (section.TitleKey is { } key)
            stack.Children.Add(Caption(Texts[key], m => new Thickness(2, m.SpacingSmall, 0, m.SpacingSmall)));

        var rows = new StackPanel();
        foreach (var definition in section.Settings)
        {
            if (rows.Children.Count > 0)
                rows.Children.Add(new Border { Height = 1 }.Sized(Border.MarginProperty, m => new Thickness(m.SpacingLarge - 2, 0))
                    .Themed(Border.BackgroundProperty, Palette.Keys.Border));

            var row = new SettingRow(definition, _services);
            _rows[definition.Key] = row;
            rows.Children.Add(row.View);
        }

        stack.Children.Add(new Border
        {
            BorderThickness = new Thickness(1),
            ClipToBounds = true,
            Child = rows,
        }.Sized(Border.CornerRadiusProperty, m => new CornerRadius(m.RadiusSoft - 4)).Themed(Border.BackgroundProperty, Palette.Keys.SurfaceRaised)
         .Themed(Border.BorderBrushProperty, Palette.Keys.Border));

        return stack;
    }

    private Control Empty()
    {
        var stack = new StackPanel
        {
            HorizontalAlignment = HorizontalAlignment.Center,
        }
            .Sized(StackPanel.SpacingProperty, m => m.SpacingMedium)
            .Sized(StackPanel.MarginProperty, m => new Thickness(0, m.SpacingLarge * 5, 0, 0));

        if (_services.Icons.Find("ui.search") is { } geometry)
            stack.Children.Add(new IconView(geometry, m => m.IconSize * 2) { HorizontalAlignment = HorizontalAlignment.Center }
                .Themed(IconView.ForegroundProperty, Palette.Keys.TextDisabled));

        stack.Children.Add(new TextBlock
        {
            Text = Texts["settings.empty"],
            HorizontalAlignment = HorizontalAlignment.Center,
        }.Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary));

        return stack;
    }

    private DialogChrome Chrome => _chrome ??= new DialogChrome(_services.Icons);

    private TextBlock Caption(string text, Func<DesignTokens.Metrics, Thickness> margin) =>
        Chrome.Caption(text, margin);

    private Control Icon(SettingsPage page, double size)
    {
        var geometry = _services.Icons.Find(page.IconKey) ?? _services.Icons.Find("settings.page");
        if (geometry is null) return new Border().Sized(Border.WidthProperty, m => m.IconOf(size)).Sized(Border.HeightProperty, m => m.IconOf(size));

        var icon = new IconView(geometry, m => m.IconOf(size)) { VerticalAlignment = VerticalAlignment.Center };

        if (page.IsModule)
            icon.Foreground = new SolidColorBrush(Color.Parse(ModuleIdentity.For(page.Module).AccentHex));
        else
            icon.Bind(IconView.ForegroundProperty, icon.GetResourceObservable("PulseAccentText"));

        return icon;
    }

    private string Title(SettingsPage page) => _services.PageTitles.Of(page);

    private void UpdateResetAll() =>
        _resetAll.IsEnabled = _services.States.AnyResettable(_services.Settings.Definitions);

    private void ResetAll()
    {
        if (!_resetConfirmation.Press())
        {
            Translate();
            return;
        }

        _services.States.ResetAll(_services.Settings.Definitions);
        Translate();
        Rebuild();
    }
}

public interface ISettingsDialog
{
    Task ShowAsync(CancellationToken ct = default);

    Task ShowAsync(string page, CancellationToken ct = default);

    Task ShowSettingAsync(string key, CancellationToken ct = default);
}

public sealed class SettingsDialog(IDialogService dialogs, SettingsViewServices services) : ISettingsDialog
{
    private readonly IDialogService _dialogs = dialogs ?? throw new ArgumentNullException(nameof(dialogs));
    private readonly SettingsViewServices _services = services ?? throw new ArgumentNullException(nameof(services));

    public Task ShowAsync(CancellationToken ct = default) => Show(new SettingsView(_services), ct);

    public Task ShowAsync(string page, CancellationToken ct = default) => Show(new SettingsView(_services, page), ct);

    public Task ShowSettingAsync(string key, CancellationToken ct = default) => Show(new SettingsView(_services, initialSetting: key), ct);

    private Task Show(SettingsView view, CancellationToken ct) => _dialogs.ShowAsync(
        view,
        new DialogOptions
        {
            TitleKey = "dialog.settings.title",
            PreferredWidth = 940,
            PreferredHeight = 660,
            AccessibleDescription = _services.Texts["dialog.settings.description"],
        },
        ct);
}
