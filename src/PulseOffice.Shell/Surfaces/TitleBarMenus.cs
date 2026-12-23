using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using PulseOffice.Localization;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;

namespace PulseOffice.Shell.Surfaces;

public sealed class TitleBarMenus
{
    private readonly Panel _host;
    private readonly CommandSurfaceFactory _surfaces;
    private readonly IDialogService _dialogs;
    private readonly ICommandPaletteSource _palette;
    private readonly IIconCatalog _icons;
    private readonly ITextCatalog _texts;
    private readonly IInterfaceLock _interfaceLock;
    private readonly Button _drawerButton;
    private CommandContext _context = CommandContext.Empty;

    public TitleBarMenus(
        Panel host,
        CommandSurfaceFactory surfaces,
        IDialogService dialogs,
        ICommandPaletteSource palette,
        IIconCatalog icons,
        ITextCatalog texts,
        IInterfaceLock interfaceLock)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _surfaces = surfaces ?? throw new ArgumentNullException(nameof(surfaces));
        _dialogs = dialogs ?? throw new ArgumentNullException(nameof(dialogs));
        _palette = palette ?? throw new ArgumentNullException(nameof(palette));
        _icons = icons ?? throw new ArgumentNullException(nameof(icons));
        _texts = texts ?? throw new ArgumentNullException(nameof(texts));
        _interfaceLock = interfaceLock ?? throw new ArgumentNullException(nameof(interfaceLock));

        _drawerButton = new Button
        {
            Content = _icons.Find("ui.menu") is { } geometry ? new IconView(geometry, m => m.IconSize) : new TextBlock { Text = "≡" },
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Background = Avalonia.Media.Brushes.Transparent,
            BorderThickness = default,
        }
            .Sized(Button.WidthProperty, m => Math.Max(40, m.TitleBarHeight - 4))
            .Sized(Button.HeightProperty, m => Math.Max(40, m.TitleBarHeight - 4))
            .Sized(Button.CornerRadiusProperty, m => new CornerRadius(m.RadiusTight));
        _drawerButton.Classes.Add("menuDrawerButton");
        _drawerButton.Click += (_, _) => _ = OpenDrawerAsync();

        _host.PropertyChanged += (_, change) =>
        {
            if (change.Property == InterfaceMetrics.CurrentProperty
                && change.GetOldValue<DesignTokens.Metrics>()?.PrefersMenuDrawer != change.GetNewValue<DesignTokens.Metrics>()?.PrefersMenuDrawer)
                Show(_context);
        };
    }

    public Button DrawerButton => _drawerButton;

    public bool ShowsDrawerButton => _host.Children.Contains(_drawerButton);

    public void Show(CommandContext context)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _host.Children.Clear();
        if (InterfaceMetrics.GetCurrent(_host).PrefersMenuDrawer)
        {
            AutomationProperties.SetName(_drawerButton, _texts["menuDrawer.title"]);
            ToolTip.SetTip(_drawerButton, _texts["menuDrawer.title"]);
            _host.Children.Add(_drawerButton);
        }
        else
        {
            var bar = _surfaces.BuildMenu(context);
            Avalonia.Automation.AutomationProperties.SetName(bar, _texts["a11y.menuBar"]);
            _host.Children.Add(bar);
        }
    }

    public MenuDrawerView? OpenDrawer { get; private set; }

    public async Task OpenDrawerAsync()
    {
        if (OpenDrawer is not null || _dialogs.IsDialogOpen || _interfaceLock.IsLocked || _surfaces.Blocked?.Invoke() == true) return;

        var context = _context;
        var drawer = new MenuDrawerView(_surfaces.MenuTree(context), query => _palette.Sections(query, context), _icons, _texts);
        OpenDrawer = drawer;
        CommandDefinition? chosen;
        try
        {
            chosen = await _dialogs.ShowAsync<CommandDefinition>(drawer, new DialogOptions
            {
                TitleKey = "menuDrawer.title",
                DocksAtStart = true,
                CanCancelWithBackdrop = true,
                AccessibleDescription = _texts["menuDrawer.description"],
            });
        }
        finally
        {
            OpenDrawer = null;
        }

        if (chosen is null) return;
        if (drawer.Query.Length > 0) _palette.Chosen(chosen);
        _surfaces.Invoke(chosen);
    }
}
