using System.Globalization;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.Foundation.Modules;
using PulseOffice.Platform;
using PulseOffice.Shell.Surfaces;
using PulseOffice.Localization;
using PulseOffice.Settings;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Icons;
using Avalonia.Input;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Controls.Navigation;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Shortcuts;
using PulseOffice.UI.Theming;

namespace PulseOffice.Shell;

public sealed class ShellWindow : Window, IShellPresenter, INotificationActionRunner, IShellWindowHandle, IShellWindowScopeOwner, IDragPictureHost
{
    private readonly Func<IShellWindowHost> _windowHost;
    private readonly ShellWindowStanding _standing;
    private readonly ApplicationQuitTarget _applicationQuit;

    private readonly IWindowChrome _chrome;
    private readonly PulseOffice.UI.Controls.Services.IInterfaceLock _interfaceLock;
    private readonly PulseOffice.UI.Controls.Navigation.IWindowRegionCycle _regionCycle;
    private readonly CommandSurfaceFactory _surfaces;
    private readonly IStatusBarService _status;

    private readonly DocumentTabCloser _closer;
    private readonly IAccentService _accent;

    private readonly TitleBar _titleBar;
    private readonly StatusBarView _statusBar;

    private readonly RibbonView _ribbon;
    private readonly DocumentTabsView _documentTabs;
    private readonly Panel _workspaceHost;
    private readonly SidePanelView _sidePanel;
    private readonly Panel _sidePanelHost;
    private readonly NarrowWindowSidePanel _narrowPanel;

    private readonly DialogHost _dialogHost;
    private readonly IShortcutDispatcher _shortcuts;
    private readonly PulseOffice.UI.Controls.Text.ITextEditingRouter _textEditing;
    private readonly PulseOffice.UI.Controls.Services.IDocumentKeyScope _keys;

    private readonly IDocumentWorkspace _workspace;
    private readonly IRecentDocuments _recent;
    private readonly Control _ribbonLayer;
    private readonly ISettingsService _settings;
    private readonly IApplicationVisibility _applicationVisibility;

    public ShellWindow(
        IWindowChromeProvider chromeProvider,
        CommandSurfaceFactory surfaces,
        IStatusBarService status,
        IAccentService accent,
        IDocumentWorkspace workspace,
        DialogHost dialogHost,
        IShortcutDispatcher shortcuts,
        PulseOffice.UI.Controls.Text.ITextEditingRouter textEditing,
        Func<IUnsavedChangesGuard> guard,
        ITextCatalog texts,
        IIconCatalog icons,
        SidePanelView sidePanel,
        ShellWindowScope scope,
        ISettingsService settings,
        IRecentDocuments recent,
        PulseOffice.UI.Controls.Ribbon.RibbonServices ribbonServices,
        PulseOffice.UI.Controls.Services.IRibbonStateNotifier ribbonState,
        INotificationCenter notifications,
        INotificationHistory history,
        PulseOffice.UI.Controls.Services.IDocumentKeyScope keys,
        IApplicationVisibility applicationVisibility,
        IDocumentFormatFamily formatFamily,
        ICommandPaletteSource paletteSource,
        PulseOffice.UI.Commands.Shortcuts.IGestureNotation notation,
        IStatusZoomSource statusZoom,
        PulseOffice.UI.Controls.Navigation.IWindowRegionCycle regionCycle,
        PulseOffice.UI.Controls.Services.IInterfaceLock interfaceLock,
        Func<IShellWindowHost> windowHost,
        ApplicationQuitTarget applicationQuit,
        IDocumentModuleOf modules,
        PulseOffice.UI.Controls.Services.IToolTipDismissal toolTips,
        IFullScreenMode fullScreen,
        PulseOffice.UI.Controls.Popovers.IPromptAnchor? promptAnchor = null,
        PulseOffice.UI.Controls.Exchange.IPasteOptionsOffer? pasteOffer = null,
        IReservedChordRelay? reservedChords = null)
    {
        reservedChords?.Attach(this);
        _promptAnchor = promptAnchor;
        _modules = modules ?? throw new ArgumentNullException(nameof(modules));
        _windowHost = windowHost ?? throw new ArgumentNullException(nameof(windowHost));
        _standing = new ShellWindowStanding(this, _windowHost);
        _applicationQuit = applicationQuit ?? throw new ArgumentNullException(nameof(applicationQuit));
        ArgumentNullException.ThrowIfNull(workspace);
        ArgumentNullException.ThrowIfNull(dialogHost);
        ArgumentNullException.ThrowIfNull(sidePanel);
        Scope = scope ?? throw new ArgumentNullException(nameof(scope));
        _interfaceLock = interfaceLock ?? throw new ArgumentNullException(nameof(interfaceLock));
        _regionCycle = regionCycle ?? throw new ArgumentNullException(nameof(regionCycle));
        _statusZoom = statusZoom ?? throw new ArgumentNullException(nameof(statusZoom));
        _paletteSource = paletteSource ?? throw new ArgumentNullException(nameof(paletteSource));
        _notation = notation ?? throw new ArgumentNullException(nameof(notation));
        _formatFamily = formatFamily ?? throw new ArgumentNullException(nameof(formatFamily));
        _applicationVisibility = applicationVisibility ?? throw new ArgumentNullException(nameof(applicationVisibility));
        _keys = keys ?? throw new ArgumentNullException(nameof(keys));
        _workspace = workspace;
        _guard = guard ?? throw new ArgumentNullException(nameof(guard));
        _recent = recent ?? throw new ArgumentNullException(nameof(recent));
        _settings = settings;
        _texts = texts ?? throw new ArgumentNullException(nameof(texts));
        _icons = icons ?? throw new ArgumentNullException(nameof(icons));

        _dialogHost = dialogHost;
        _shortcuts = shortcuts ?? throw new ArgumentNullException(nameof(shortcuts));
        _textEditing = textEditing ?? throw new ArgumentNullException(nameof(textEditing));

        ArgumentNullException.ThrowIfNull(chromeProvider);

        _chrome = chromeProvider.Current;
        _surfaces = surfaces;
        BindSurfaces();
        _dialogHost.CollapsedChanged += (_, _) => OnPickingChanged();
        _status = status;
        _closer = new DocumentTabCloser(workspace, status);
        _accent = accent;

        Title = "PulseOffice";
        Width = 1280;
        Height = 800;
        MinWidth = 720;
        MinHeight = 480;

        ExtendClientAreaToDecorationsHint = true;

        this.Sized(ShellWindow.ExtendClientAreaTitleBarHeightHintProperty, m => m.TitleBarHeight);

        WindowDecorations = WindowDecorations.Full;

        _decorated = new DecoratedWindow(this);
        if (_chrome.DrawsCaptionButtons) UseOwnCaptionButtons();

        _titleBar = new TitleBar(_chrome, _texts);
        Menus = new TitleBarMenus(_titleBar.MenuHost, _surfaces, _dialogHost, _paletteSource, _icons, _texts, _interfaceLock);

        _titleBar.UseCommandSearch(
            _icons.Find("shell.view.commandPalette"),
            "titlebar.search",
            _surfaces.GestureText("shell.view.commandPalette", _context),
            () => _ = ShowCommandPaletteAsync());
        _statusBar = new StatusBarView(_status);
        _statusBar.UseHistory(new NotificationHistoryButton(history, _icons, _texts, this));
        _zoom = new ShellStatusZoom(_statusZoom, _surfaces, () => _context, _icons, _texts);
        _statusBar.UseZoom(_zoom.View);
        _statusBar.CommandRequested += (_, commandId) =>
        {
            if (_surfaces.FindCommand(commandId) is { } command) _surfaces.Execute(command, _context);
        };
        _ribbon = new RibbonView(ribbonServices);
        _ribbon.KeyTipsBlocked = () => _interfaceLock.IsLocked || _dialogHost.IsDialogOpen;
        _ribbon.KeyTips.Opened += (_, _) =>
        {
            foreach (var menu in _titleBar.MenuHost.Children.OfType<Menu>()) menu.Close();
        };
        _ribbon.CommandInvoked += (_, invocation) =>
        {
            if (!invocation.KeepFocus && _workspace.Active is { } active) FocusShownDocument(active);
            if (_surfaces.FindCommand(invocation.CommandId) is { } command)
                _surfaces.Execute(command, _context with { Argument = invocation.Argument });
        };
        _ribbonState = ribbonState ?? throw new ArgumentNullException(nameof(ribbonState));
        _ribbonState.StateChanged += OnRibbonStateChanged;

        _documentTabs = new DocumentTabsView(workspace, texts);
        _documentTabs.CloseRequested += (_, document) => _ = _closer.CloseAsync(_guard(), [document]);
        _documentTabs.CloseManyRequested += (_, documents) => _ = _closer.CloseAsync(_guard(), documents);
        _documentTabs.MoveToNewWindowRequested += (_, document) => _windowHost().TearOff(document, null);
        _documentTabs.TearOffRequested += (_, request) => _windowHost().DropAt(request.Document, request.ScreenPoint);
        _ribbon.KeyTipRegions.Add(new PulseOffice.UI.Controls.Ribbon.MenuKeyTipRegion(_titleBar.MenuHost, _ribbon.KeyTipCollector));
        _ribbon.KeyTipRegions.Add(_documentTabs);
        _ribbon.KeyTipRegions.Add(new PulseOffice.UI.Controls.Ribbon.ButtonKeyTipRegion(_statusBar, _ribbon.KeyTipCollector));
        _workspaceHost = new Panel();
        _sidePanel = sidePanel;
        _ = new SidePanelWidths(sidePanel, workspace, settings);
        _narrowPanel = new NarrowWindowSidePanel(sidePanel);
        (toolTips ?? throw new ArgumentNullException(nameof(toolTips))).Attach(this, sidePanel);
        PropertyChanged += (_, change) =>
        {
            if (change.Property != BoundsProperty) return;
            _narrowPanel.Resized(Bounds.Width);
        };
        _workspaceHost.Themed(Panel.BackgroundProperty, Palette.Keys.Surface);

        var workArea = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        _workArea = workArea;

        var documentLayer = new Avalonia.Controls.Primitives.VisualLayerManager { Child = _workspaceHost, EnableAdornerLayer = true };
        var documentArea = new Panel { Children = { documentLayer } };
        if (pasteOffer is not null)
        {
            _pasteOptions = new ShellPasteOptions(pasteOffer, workspace, texts, _icons);
            documentArea.Children.Add(_pasteOptions.View);
        }
        Grid.SetColumn(documentArea, 0);
        _sidePanelHost = new Panel { Children = { _sidePanel } };
        Grid.SetColumn(_sidePanelHost, 1);

        workArea.Children.Add(documentArea);
        workArea.Children.Add(_sidePanelHost);

        var layout = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,Auto,*,Auto") };

        Grid.SetRow(_titleBar, 0);

        _ribbonLayer = new Border
        {
            Child = _ribbon,
            BoxShadow = BoxShadows.Parse("0 2 10 -4 #26000000"),
        };

        Grid.SetRow(_ribbonLayer, 1);
        Grid.SetRow(_documentTabs, 2);
        Grid.SetRow(workArea, 3);
        Grid.SetRow(_statusBar, 4);

        var header = new PulseHeaderBackdrop();
        Grid.SetRowSpan(header, 2);
        header.LendInkTo(_titleBar, _ribbonLayer);
        layout.LayoutUpdated += (_, _) => header.FreeBand = _titleBar.FreeBand.StartingAfter(_ribbon.TabsRight);
        layout.Children.Add(header);
        layout.Children.Add(_titleBar);
        layout.Children.Add(_ribbonLayer);
        layout.Children.Add(_documentTabs);
        layout.Children.Add(workArea);
        layout.Children.Add(_statusBar);

        _toasts = new NotificationToastHost(notifications, _icons, _texts, this, entry => entry.Notification.Origin is null || ReferenceEquals(entry.Notification.Origin, Scope));
        dialogHost.Content = new Panel { Children = { layout, _toasts } };
        dialogHost.DialogsChanged += (_, _) => notifications.SetCovered(dialogHost, dialogHost.IsDialogOpen);
        Closed += (_, _) => notifications.SetCovered(dialogHost, false);
        var surface = new Panel
        {
            Children =
            {
                dialogHost,
                DragLayer,
            },
        };
        Activated += (_, _) => OnWindowActivated();
        Deactivated += (_, _) =>
        {
            var only = _standing.IsOnlyWindow;
            _toasts.IsVisible = only;
            _statusBar.IsFrozen = !only;
        };
        PaintSurface(surface);
        Content = surface;

        ApplyVisibility();

        settings.Changed += OnSettingsChanged;

        _accent.SetModule(this, ModuleKind.Shell);
        if (_accent.ActiveModule == ModuleKind.Shell) _accent.SetActiveModule(ModuleKind.Shell);

        if (_chrome.MenuPlacement == MenuPlacement.SystemMenuBar)
        {
            NativeMenu.SetMenu(this, _nativeMenu);
            if (Application.Current is { } application)
            {
                var existing = NativeMenu.GetMenu(application);
                var menu = new ApplicationMenu(_texts, ExecuteById, _applicationVisibility, existing).Menu;
                if (existing is null) NativeMenu.SetMenu(application, menu);
            }
        }

        ShowWelcome();

        var shellKeys = new ShellWindowKeys(this,
            new ShellWindowKeyParts(_ribbon, _workspaceHost, _sidePanel, _statusBar, _pasteOptions, () => _context, FocusShownDocument),
            _interfaceLock, _textEditing, _dialogHost, _surfaces, _shortcuts, _keys, _regionCycle, _workspace, fullScreen);
        AddHandler(KeyDownEvent, shellKeys.PreviewKeyDown, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        AddHandler(KeyUpEvent, (_, e) => _pasteOptions?.KeyUp(e), Avalonia.Interactivity.RoutingStrategies.Tunnel);
        AddHandler(TextInputEvent, (_, e) => e.Handled |= _interfaceLock.IsLocked, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        _interfaceLock.Changed += OnInterfaceLockChanged;
        AddHandler(KeyDownEvent, shellKeys.KeyDown, Avalonia.Interactivity.RoutingStrategies.Bubble);
        AddHandler(KeyDownEvent, shellKeys.UnhandledKeyDown, Avalonia.Interactivity.RoutingStrategies.Bubble);

        _texts.LanguageChanged += OnLanguageChanged;

        _workspace.DocumentClosed += (_, _) => Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            if (_workspace.Active is null) ShowWelcome();
        });
        _workspace.DocumentDetached += (_, document) =>
        {
            _workspaceHost.Children.Remove(document.View);
            Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                if (_workspace.Active is null) ShowWelcome();
            });
        };

        _contextRefresh = new CoalescedRefresh(() => UpdateForContext(_workspace.Context));
        _workspace.ContextChanged += (_, _) => _contextRefresh.Request();
        _workspace.ActiveChanged += (_, document) => ShowDocument(document);
        _workspace.ActiveUpdated += (_, document) =>
        {
            ShowDocumentName(document);
            OnRibbonStateChanged(this, EventArgs.Empty);
        };
    }

    private readonly NotificationToastHost _toasts;
    private readonly PulseOffice.UI.Controls.Services.IRibbonStateNotifier _ribbonState;
    private readonly Grid _workArea;

    private bool _ribbonRefreshPending;

    private void OnRibbonStateChanged(object? sender, EventArgs e)
    {
        if (_ribbonRefreshPending) return;
        _ribbonRefreshPending = true;
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            _ribbonRefreshPending = false;
            RefreshRibbon();
        }, Avalonia.Threading.DispatcherPriority.Background);
    }

    private void OnSettingsChanged(object? sender, SettingChangedEventArgs e) =>
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            ApplyVisibility();
            if (e.Key == ShellSettingKeys.DefaultFormat) ShowFormat(_workspace.Active);
        });

    private void ShowFormat(OpenDocument? document)
    {
        using var writing = _status.WritingFor(this);
        _status.Register("shell.format", StatusSegmentKind.Permanent).Text = _formatFamily.Of(document?.Path ?? document?.LoadingPath);
    }

    private void OnInterfaceLockChanged(object? sender, EventArgs e)
    {
        _workArea.IsHitTestVisible = !_interfaceLock.IsLocked;
        _ribbonLayer.IsHitTestVisible = !_interfaceLock.IsLocked;
        Cursor = _interfaceLock.IsLocked ? new Cursor(StandardCursorType.Wait) : Cursor.Default;
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        _status.DismissTransient();
        UpdateForContext(_context);
        if (_workspace.Active is null) ShowWelcome();
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        _contextRefresh.Stop();
        _ribbonState.StateChanged -= OnRibbonStateChanged;
        _settings.Changed -= OnSettingsChanged;
        _interfaceLock.Changed -= OnInterfaceLockChanged;
        _texts.LanguageChanged -= OnLanguageChanged;
        _accent.Release(this);
        _dialogHost.Release();
        RebindSurfacesToFocusedWindow();
    }

    private void RebindSurfacesToFocusedWindow()
    {
        try
        {
            if (_windowHost().Focused is ShellWindow focused && !ReferenceEquals(focused, this)) focused.BindSurfaces();
        }
        catch (InvalidOperationException)
        {
        }
    }

    public ShellWindowScope Scope { get; }

    public IDocumentWorkspace Workspace => _workspace;

    public void Show(PixelPoint? position) => Show(position, (position ?? Screens.Primary?.WorkingArea.Center) is { } at ? Screens.ScreenFromPoint(at) : null);

    public void ShowOnScreenOf(IShellWindowHandle other) => Show(null, other is Window beside ? Screens.ScreenFromWindow(beside) : null);

    private void Show(PixelPoint? position, Avalonia.Platform.Screen? wanted)
    {
        if ((wanted ?? Screens.Primary) is { } screen)
        {
            var grabbed = position is { } pointer ? WorkAreaPlacement.UnderPointer(pointer, screen.Scaling) : (PixelPoint?)null;
            var placed = WorkAreaPlacement.Fit(screen.WorkingArea, screen.Scaling, new Size(Width, Height), grabbed);
            WindowStartupLocation = WindowStartupLocation.Manual;
            Width = placed.Size.Width;
            Height = placed.Size.Height;
            Position = placed.Position;
        }

        Show();
    }

    public bool Contains(PixelPoint screenPoint) =>
        IsVisible && new PixelRect(Position, PixelSize.FromSize(ClientSize, RenderScaling)).Contains(screenPoint);

    public int TabIndexAt(PixelPoint screenPoint)
    {
        if (!_documentTabs.IsEffectivelyVisible) return -1;
        return _documentTabs.TabIndexAtScreen(screenPoint);
    }

    private void BindSurfaces()
    {
        _surfaces.Blocked = () => _dialogHost.IsDialogOpen || _interfaceLock.IsLocked;
        _surfaces.Suspended = () => _dialogHost.IsCollapsed;
    }

    public void FreezeStatusBar() => _statusBar.IsFrozen = true;

    public void SettleLayout()
    {
        if (_workspace.Active is { } active)
        {
            if (active.View is IActiveContextClaim claim) claim.ClaimActiveContext();
            active.View.InvalidateMeasure();
            active.View.InvalidateVisual();
        }
        UpdateForContext(_workspace.Context);
        UpdateLayout();
    }

    private void FreezeOtherStatusBars()
    {
        try
        {
            foreach (var other in _windowHost().Windows.OfType<ShellWindow>().Where(window => !ReferenceEquals(window, this))) other.FreezeStatusBar();
        }
        catch (InvalidOperationException)
        {
        }
    }

    private EventHandler? _takingFocus;

    event EventHandler? IShellWindowHandle.Activated
    {
        add => _takingFocus += value;
        remove => _takingFocus -= value;
    }

    private void OnWindowActivated()
    {
        _takingFocus?.Invoke(this, EventArgs.Empty);
        _toasts.IsVisible = true;
        _statusBar.IsFrozen = false;
        FreezeOtherStatusBars();
        BindSurfaces();
        if (_workspace.Active is { View: IActiveContextClaim claim } && !_standing.IsOnlyWindow) claim.ClaimActiveContext();
        if (_workspace.Active is { } active) ShowDocumentName(active);
        UpdateForContext(_workspace.Context);
    }

    private void ShowDocument(OpenDocument document)
    {
        if (_workspaceHost.Children.Count != 1
            || !ReferenceEquals(_workspaceHost.Children[0], document.View))
        {
            _workspaceHost.Children.Clear();
            _workspaceHost.Children.Add(document.View);
        }

        ShowDocumentName(document);
        ApplyVisibility();
        FocusShownDocument(document);
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            if (ReferenceEquals(_workspace.Active, document)) FocusShownDocument(document);
        }, Avalonia.Threading.DispatcherPriority.Loaded);
    }

    private void FocusShownDocument(OpenDocument document)
    {
        if (_dialogHost.IsDialogOpen) return;
        if (document.View is IDocumentFocusTarget target) target.FocusDocument();
        else document.View.Focus();
    }

    private readonly IDocumentFormatFamily _formatFamily;

    private void ShowDocumentName(OpenDocument document)
    {
        _documentTabs.Refresh();
        using var writing = _status.WritingFor(this);
        _status.ActiveModule = document.IsLoading ? PulseOffice.Foundation.Modules.ModuleKind.Shell : document.Module;
        ShowFormat(document);

        var title = TitleOf(document);
        Title = $"{title} — PulseOffice";
        ShowTitleInChrome(title);
    }

    private string TitleOf(OpenDocument document)
    {
        var title = document.DisplayName;
        if (_formatFamily.IsTemplate(document.Path)) title = _texts.Format("title.template", title);
        if (document.IsReadOnly) title = _texts.Format("title.readOnly", title);
        return title;
    }

    private readonly ShellPasteOptions? _pasteOptions;

    private readonly IDocumentModuleOf _modules;

    private readonly DecoratedWindow _decorated;


    public async Task ShowCommandPaletteAsync()
    {
        if (_dialogHost.IsDialogOpen) return;

        var palette = new CommandPaletteView(
            query => _paletteSource.Sections(query, _context),
            _icons,
            _notation,
            _texts["palette.placeholder"],
            _texts["palette.empty"]);

        var chosen = await _dialogHost.ShowAsync<CommandDefinition>(palette, new DialogOptions
        {
            TitleKey = "palette.title",
            PreferredWidth = 640,
            CanCancelWithBackdrop = true,
            AccessibleDescription = _texts["palette.description"],
        });

        if (chosen is null) return;

        _paletteSource.Chosen(chosen);
        if (_titleBar.CommandSearch is { IsEffectivelyVisible: true } search) _promptAnchor?.Note(search);
        _surfaces.Execute(chosen, _context);
    }

    private readonly PulseOffice.UI.Controls.Popovers.IPromptAnchor? _promptAnchor;

    private void ShowTitleInChrome(string? title)
    {
        _titleBar.TitleHost.Children.Clear();

        if (string.IsNullOrEmpty(title)) return;

        _titleBar.TitleHost.Children.Add(new TextBlock
        {
            Text = title,
            FontWeight = FontWeight.Medium,
            VerticalAlignment = VerticalAlignment.Center,
        }
            .Sized(TextBlock.FontSizeProperty, m => m.FontSize)
            .Sized(TextBlock.MarginProperty, m => new Thickness(0, 0, m.SpacingMedium, 0))
            .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary));
    }

    public Panel WorkspaceHost => _workspaceHost;

    public TitleBarMenus Menus { get; }

    private CommandContext _context = CommandContext.Empty;

    public Canvas DragLayer { get; } = new() { IsHitTestVisible = false, ClipToBounds = true };

    private readonly NativeMenu _nativeMenu = new();

    private readonly ITextCatalog _texts;

    private readonly ICommandPaletteSource _paletteSource;

    private readonly IStatusZoomSource _statusZoom;

    private readonly ShellStatusZoom _zoom;

    private readonly PulseOffice.UI.Commands.Shortcuts.IGestureNotation _notation;

    private readonly IIconCatalog _icons;

    private readonly Func<IUnsavedChangesGuard> _guard;

    public Task CloseActiveDocumentAsync() =>
        _workspace.Active is { } active ? _closer.CloseAsync(_guard(), [active]) : Task.CompletedTask;

    public void RequestQuit()
    {
        if (_standing.IsOnlyWindow) Close();
        else _applicationQuit.Quit();
    }

    public void RefreshSurfaces() => UpdateForContext(_context);

    private void OnPickingChanged()
    {
        var picking = _dialogHost.IsCollapsed;
        _ribbon.IsEnabled = !picking;
        _ribbon.Opacity = picking ? 0.45 : 1;
        _documentTabs.Opacity = picking ? 0.45 : 1;
        _documentTabs.IsEnabled = !picking;
        if (_titleBar.CommandSearch is { } search) search.IsEnabled = !picking;
        _titleBar.MenuHost.IsEnabled = !picking;
        RefreshSurfaces();
    }

    private void RefreshRibbon()
    {
        if (_standing.AnotherHasFocus) return;
        RefreshZoom();
        if (_workspace.Active is null) return;
        _ribbon.Update(_surfaces.BuildRibbon(_context), _workspace.Active?.IsLoading != true);
    }

    private void RefreshZoom()
    {
        if (_workspace.Active is null) _zoom.Hide();
        else if (!_standing.AnotherHasFocus) _zoom.Show(_context);
    }

    private void ShowAccent(ModuleKind module)
    {
        _accent.SetModule(this, module);
        if (!_standing.AnotherHasFocus) _accent.SetActiveModule(module);
    }

    private void ExecuteById(string id)
    {
        if (_surfaces.FindCommand(id) is { } command) _surfaces.Execute(command, _context);
    }

    public void UpdateForContext(CommandContext context)
    {
        _context = context;
        RefreshZoom();

        if (_chrome.MenuPlacement == MenuPlacement.SystemMenuBar) _surfaces.FillNativeMenu(_nativeMenu, context);
        else Menus.Show(context);

        if (!_standing.AnotherHasFocus) _ribbon.Update(_surfaces.BuildRibbon(context), _workspace.Active?.IsLoading != true);

        _narrowPanel.ModuleShown(context.Module);
        if (context.Module != ModuleKind.Shell) ShowAccent(context.Module);
        else if (_workspace.Active is null) ShowAccent(ModuleKind.Shell);

        _statusBar.ShowModule(
            context.Module == ModuleKind.Shell ? null : ModuleIdentity.For(context.Module).BrandName,
            context.Module == ModuleKind.Shell ? null : ModuleIdentity.For(context.Module).AccentHex);
        _statusBar.Refresh();
        var paletteGesture = _surfaces.GestureText("shell.view.commandPalette", _context);
        _titleBar.ShowSearchGesture(paletteGesture);
        foreach (var start in _workspaceHost.Children.OfType<StartView>()) start.ShowPaletteGesture(paletteGesture);
    }

    private readonly CoalescedRefresh _contextRefresh;

    private bool _welcomeHeld;

    public void HoldWelcome()
    {
        _welcomeHeld = true;
        if (_workspace.Active is null) _workspaceHost.Children.RemoveAll(_workspaceHost.Children.OfType<StartView>().ToList());
    }

    public void ReleaseWelcome()
    {
        if (!_welcomeHeld) return;
        _welcomeHeld = false;
        if (_workspace.Active is null) ShowWelcome();
    }

    public bool ShowsWelcome => _workspaceHost.Children.OfType<StartView>().Any();

    private void ShowWelcome()
    {
        if (_welcomeHeld || _applicationQuit.IsRequested) return;
        var start = new StartView(_recent, _texts, _icons, null, _modules);
        start.ShowPaletteGesture(_surfaces.GestureText("shell.view.commandPalette", _context));

        start.CommandRequested += (_, id) =>
        {
            if (_surfaces.FindCommand(id) is { } command) _surfaces.Execute(command, _context);
        };

        _workspaceHost.Children.Clear();
        _workspaceHost.Children.Add(start);

        ApplyVisibility();

        using var writing = _status.WritingFor(this);
        _status.ActiveModule = PulseOffice.Foundation.Modules.ModuleKind.Shell;
        ShowFormat(null);
        ShowTitleInChrome(null);
        Title = "PulseOffice";
        _status.Register("shell.ready", StatusSegmentKind.Contextual, PulseOffice.Foundation.Modules.ModuleKind.Shell).Text = _texts["status.ready"];
        _statusBar.Refresh();
    }

    private void PaintSurface(Panel surface)
    {
        if (!_chrome.DrawsWindowShadow)
        {
            this.Themed(BackgroundProperty, Palette.Keys.Canvas);
            return;
        }

        TransparencyLevelHint = [WindowTransparencyLevel.Transparent];
        Background = Brushes.Transparent;
        surface.Themed(Panel.BackgroundProperty, Palette.Keys.Canvas);
        surface.Margin = FrameAndShadow(WindowDecorationMargin);
        PropertyChanged += (_, change) =>
        {
            if (change.Property != WindowDecorationMarginProperty) return;
            surface.Margin = FrameAndShadow(WindowDecorationMargin);
            PublishShadow();
        };
        PublishShadow();
        if (_chrome.TiledEdges is { } tiledEdges) _decorated.Bound = new TiledEdgeShadow(this, tiledEdges).Bind;
        Opened += (_, _) => PublishShadow();
        ScalingChanged += (_, _) => PublishShadow();
    }

    private void PublishShadow()
    {
        if (_chrome.ShadowExtents is not { } extents || TryGetPlatformHandle() is not { HandleDescriptor: "XID" } handle) return;
        var shadow = FrameAndShadow(WindowDecorationMargin);
        extents.Publish(handle.Handle, ShadowExtents.Around(shadow.Left, shadow.Right, shadow.Top, shadow.Bottom, RenderScaling));
    }

    private Thickness FrameAndShadow(Thickness decorationMargin) =>
        new(decorationMargin.Left,
            Math.Max(0, decorationMargin.Top - ExtendClientAreaTitleBarHeightHint),
            decorationMargin.Right,
            decorationMargin.Bottom);

    private void UseOwnCaptionButtons()
    {
        if (Application.Current?.TryGetResource(typeof(Avalonia.Controls.Chrome.WindowDrawnDecorations), null, out var found) != true
            || found is not Avalonia.Styling.ControlTheme standard
            || standard.Setters.OfType<Avalonia.Styling.Setter>().FirstOrDefault(setter => setter.Property == Avalonia.Controls.Chrome.WindowDrawnDecorations.TemplateProperty)?.Value
                is not Avalonia.Controls.Chrome.IWindowDrawnDecorationsTemplate template)
            return;

        WindowDecorationsTheme = new Avalonia.Styling.ControlTheme(typeof(Avalonia.Controls.Chrome.WindowDrawnDecorations))
        {
            BasedOn = standard,
            Setters =
            {
                new Avalonia.Styling.Setter(Avalonia.Controls.Chrome.WindowDrawnDecorations.TemplateProperty, new BorderOnlyDecorationsTemplate(template)),
                new Avalonia.Styling.Setter(DrawnDecorationsOwner.WindowProperty, _decorated),
            },
        };
    }

    private void ApplyVisibility()
    {
        var mode = _settings.Get<string>(ShellSettingKeys.InterfaceMode);
        var working = _workspace.Active is not null;

        _ribbonLayer.IsVisible = working;

        _ribbon.Compact = mode == "compact";
        _documentTabs.IsVisible = working;
        _sidePanelHost.IsVisible = working;
    }

    public void Run(NotificationAction action)
    {
        if (_dialogHost.IsDialogOpen) return;

        try
        {
            switch (action)
            {
                case CallbackNotificationAction callback:
                    callback.Run();
                    break;
                case CommandNotificationAction command
                    when _surfaces.FindCommand(command.CommandId) is { } definition:
                    _surfaces.Execute(definition, _context);
                    break;
            }
        }
        catch (Exception failure) when (failure is not OutOfMemoryException)
        {
            _status.Report(_texts.Format("notification.action.failed", failure.Message), NotificationSeverity.Error);
        }
    }
}
