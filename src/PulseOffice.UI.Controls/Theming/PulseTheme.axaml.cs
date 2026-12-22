using Avalonia.Markup.Xaml;
using Avalonia.Styling;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Theming;

public sealed class PulseTheme : Styles
{
    public PulseTheme()
    {
        Resources = new MetricResources(DesignTokens.For(InterfaceDensity.Compact));
        AvaloniaXamlLoader.Load(this);
        Popups.Attach();
    }

    public OpaquePopupSurfaces Popups { get; } = new();
}
