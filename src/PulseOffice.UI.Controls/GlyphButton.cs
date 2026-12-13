using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using PulseOffice.UI.Icons;

namespace PulseOffice.UI.Controls;

public sealed class GlyphButton : Button
{
    private const double GlyphSize = 14;

    public GlyphButton(IconGeometry glyph, string name, Action run)
    {
        ArgumentNullException.ThrowIfNull(glyph);
        ArgumentNullException.ThrowIfNull(run);
        Content = new IconView(glyph, GlyphSize);
        Width = 28;
        Height = 26;
        Padding = new Thickness(0);
        HorizontalContentAlignment = HorizontalAlignment.Center;
        VerticalContentAlignment = VerticalAlignment.Center;
        VerticalAlignment = VerticalAlignment.Center;
        Classes.Add("ribbon");
        AutomationProperties.SetName(this, name);
        ToolTip.SetTip(this, name);
        Click += (_, _) => run();
    }

    protected override Type StyleKeyOverride => typeof(Button);
}
