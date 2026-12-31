using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Theming;

public sealed class PulseTheme : Styles
{
    static PulseTheme()
    {
        AutomationProperties.ClassNameOverrideProperty.OverrideDefaultValue<Control>(string.Empty);
        AutomationProperties.ControlTypeOverrideProperty.OverrideDefaultValue<UserControl>(AutomationControlType.Group);
    }

    public PulseTheme()
    {
        Resources = new MetricResources(DesignTokens.For(InterfaceDensity.Compact));
        AvaloniaXamlLoader.Load(this);
        Popups.Attach();
    }

    public OpaquePopupSurfaces Popups { get; } = new();
}
