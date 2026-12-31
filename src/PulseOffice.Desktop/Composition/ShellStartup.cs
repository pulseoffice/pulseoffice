using Avalonia;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using PulseOffice.Settings;
using PulseOffice.Shell;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Theming;

namespace PulseOffice.Desktop.Composition;

public sealed class ShellStartup(IServiceProvider services)
{
    private readonly IServiceProvider _services = services;

    public ShellSurfaceRefresher Surfaces => _services.GetRequiredService<ShellSurfaceRefresher>();

    public (CommandRegistry Registry, ShellWindow Window) ComposeHeadless(PulseOffice.Diagnostics.ILogDetail? logDetail = null)
    {
        ApplySettings(logDetail);
        var registry = new ShellComposition(_services).Compose();
        StartServices(registry);
        var window = _services.GetRequiredService<ShellWindow>();
        AttachWindow(window);
        return (registry, window);
    }

    public void ApplySettings(PulseOffice.Diagnostics.ILogDetail? logDetail)
    {
        ApplyTheme();
        ApplyDensity();
        if (logDetail is not null) ApplyLogDetail(logDetail);
        _ = _services.GetRequiredService<LanguageCoordinator>();
        _services.GetRequiredService<IInterfaceCultureFollower>().Start();
        _services.GetRequiredService<PulseOffice.UI.Controls.Fonts.IInterfaceFontFollower>().Start();
        _services.GetRequiredService<PulseOffice.UI.Controls.Theming.IInterfaceDirectionFollower>().Start();
        _ = _services.GetRequiredService<PulseOffice.UI.Controls.Services.IAutoCorrectPreferences>();
        _ = _services.GetRequiredService<PulseOffice.UI.Controls.Popovers.IMenuRoom>();
    }

    public void StartServices(CommandRegistry registry)
    {
        _services.GetRequiredService<PulseOffice.UI.Controls.Text.ITextEditingMenuTexts>().Attach(_services.GetRequiredService<Application>().Resources);
        _services.GetRequiredService<SignatureStatusIndicator>().Start();
        _services.GetRequiredService<FormDesignModeOnOpen>().Start();
        _services.GetRequiredService<IDocumentLocks>().Start();
        _services.GetRequiredService<RangeLinkRefresher>().Start();
        _services.GetRequiredService<PulseOffice.UI.Controls.Fonts.IMissingFontSubstitution>().Apply();
        _ = _services.GetRequiredService<DocumentFontRegistrar>();
        _services.GetRequiredService<PulseOffice.Sheets.UI.ExternalData.ExternalLinkAutoRefresh>().Start();
        _services.GetRequiredService<PulseOffice.Sheets.UI.LedgerWorkbookLinkWatcher>().Start();
        _ = _services.GetRequiredService<PulseOffice.UI.Controls.Fonts.IFontActivation>().WarmUpAsync();

        var logger = _services.GetRequiredService<ILoggerFactory>().CreateLogger<ShellStartup>();
        var customized = _services.GetRequiredService<PulseOffice.UI.Commands.Shortcuts.IShortcutCustomization>().ApplySaved();
        if (customized > 0) logger.LogInformation("Custom shortcuts applied: {Count}", customized);

        var recent = new RecentDocumentsCoordinator(
            _services.GetRequiredService<IRecentDocuments>(),
            registry,
            path => _services.GetRequiredService<IDocumentOpenRouter>().OpenAsync(path),
            _services.GetRequiredService<IMissingRecentPrompt>(),
            new RecentFileProbe(),
            () => _services.GetRequiredService<IDocumentWorkspace>().Active?.Path);
        Surfaces.Start(registry, recent);

        logger.LogInformation("Registered commands: {Count}", registry.All.Count);
    }

    public void AttachWindow(ShellWindow window)
    {
        window.UpdateForContext(new CommandContext(ModuleKind.Shell, SelectionKind.None, DocumentState.None));
        _services.GetRequiredService<IRunMarker>().Begin();
        _ = _services.GetRequiredService<AutosaveCoordinator>();
        _services.GetRequiredService<IInterfaceFaultGuard>().Attach(Avalonia.Threading.Dispatcher.UIThread);
        _ = _services.GetRequiredService<PulseOffice.UI.Controls.Accessibility.IScrollBarAutomationNames>().Attach();
        _ = _services.GetRequiredService<PulseOffice.UI.Controls.Accessibility.IContentAutomationNames>().Attach();
        _ = _services.GetRequiredService<PulseOffice.UI.Controls.Accessibility.IStepButtonAutomationNames>().Attach();
        _ = _services.GetRequiredService<PulseOffice.UI.Controls.Accessibility.IAutomationNameChanges>().Attach();
        _ = _services.GetRequiredService<PulseOffice.UI.Controls.Accessibility.ILiveAnnouncements>().Attach();
        _ = _services.GetRequiredService<PulseOffice.UI.Controls.Services.IContextMenuKeyRouting>().Attach();
        _ = _services.GetRequiredService<PulseOffice.UI.Controls.Services.IInterfaceArrowKeys>().Attach();
        _ = _services.GetRequiredService<RecoveryCoordinator>();
        _services.GetRequiredService<IShellWindowWiring>().Attach(window);
        _services.GetRequiredService<WindowPlacementCoordinator>().Attach(window);
    }

    public void StartAfterFirstFrame() => _services.GetRequiredService<AgentModule>().Start();

    private void ApplyLogDetail(PulseOffice.Diagnostics.ILogDetail detail)
    {
        var settings = _services.GetRequiredService<ISettingsService>();
        settings.Changed += (_, e) =>
        {
            if (e.Key == ShellSettingKeys.LogLevel) detail.Apply(settings.Get<string>(ShellSettingKeys.LogLevel));
        };
        detail.Apply(settings.Get<string>(ShellSettingKeys.LogLevel));
    }

    private void ApplyDensity()
    {
        var density = _services.GetRequiredService<IDensityService>();
        var settings = _services.GetRequiredService<ISettingsService>();

        void Apply() => density.Apply(settings.Get<string>(ShellSettingKeys.Density) switch
        {
            "comfortable" => InterfaceDensity.Comfortable,
            "touch" => InterfaceDensity.Touch,
            _ => InterfaceDensity.Compact,
        });

        settings.Changed += (_, e) =>
        {
            if (e.Key == ShellSettingKeys.Density) Apply();
        };

        Apply();
    }

    private void ApplyTheme()
    {
        var application = _services.GetRequiredService<Application>();
        var theme = _services.GetRequiredService<IThemeService>();
        var settings = _services.GetRequiredService<ISettingsService>();

        theme.ThemeChanged += (_, _) => Palette.Apply(application, theme.Variant);

        void Apply() => theme.Apply(settings.Get<string>(ShellSettingKeys.Theme) switch
        {
            "light" => ThemePreference.Light,
            "dark" => ThemePreference.Dark,
            "highContrast" => ThemePreference.HighContrast,
            _ => ThemePreference.System,
        });

        settings.Changed += (_, e) =>
        {
            if (e.Key == ShellSettingKeys.Theme) Apply();
        };

        Apply();
        Palette.Apply(application, theme.Variant);
    }
}
