using PulseOffice.Foundation.Modules;
using PulseOffice.Settings;
using PulseOffice.UI.Controls;

namespace PulseOffice.Shell;

internal sealed class SidePanelWidths
{
    private readonly SidePanelView _panel;
    private readonly IDocumentWorkspace _workspace;
    private readonly ISettingsService _settings;

    public SidePanelWidths(SidePanelView panel, IDocumentWorkspace workspace, ISettingsService settings)
    {
        _panel = panel;
        _workspace = workspace;
        _settings = settings;
        workspace.ActiveChanged += (_, _) => Follow();
        panel.WidthSettled += (_, _) => Remember();
        Follow();
    }

    private string? Key => _workspace.Active?.Module is { } module and not ModuleKind.Shell ? ShellSettingKeys.SidePanelWidth(module) : null;

    private void Follow()
    {
        if (Key is { } key && _settings.Definitions.Any(definition => definition.Key == key)) _panel.PanelWidth = _settings.Get<int>(key);
    }

    private void Remember()
    {
        if (Key is not { } key || _settings.IsLocked(key) || !_settings.Definitions.Any(definition => definition.Key == key)) return;
        _settings.Set(key, (int)_panel.PanelWidth);
    }
}
