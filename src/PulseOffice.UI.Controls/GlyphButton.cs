using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls;

public sealed class GlyphButton : Button
{
    private const double GlyphSize = 14;

    public GlyphButton(IconGeometry glyph, string name, Action run)
    {
        ArgumentNullException.ThrowIfNull(glyph);
        ArgumentNullException.ThrowIfNull(run);
        Content = new IconView(glyph, m => m.IconOf(GlyphSize));
        this.Sized(WidthProperty, m => m.ControlHeight + 2).Sized(HeightProperty, m => m.ControlHeight);
        Padding = new Thickness(0);
        HorizontalContentAlignment = HorizontalAlignment.Center;
        VerticalContentAlignment = VerticalAlignment.Center;
        VerticalAlignment = VerticalAlignment.Center;
        Classes.Add("ribbon");
        Rename(name);
        Click += (_, _) => run();
    }

    public void Rename(string name)
    {
        AutomationProperties.SetName(this, name);
        ToolTip.SetTip(this, name);
    }

    protected override Type StyleKeyOverride => typeof(Button);
}
