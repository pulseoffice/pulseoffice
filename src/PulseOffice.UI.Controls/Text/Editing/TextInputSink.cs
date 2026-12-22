using Avalonia.Controls;

namespace PulseOffice.UI.Controls.Text.Editing;

public sealed class TextInputSink : TextBox, PulseOffice.UI.Controls.Services.IDocumentSurface
{
    protected override Type StyleKeyOverride => typeof(TextBox);

    public PulseOffice.UI.Controls.Accessibility.IAccessibleSurface? Accessible { get; set; }

    protected override Avalonia.Automation.Peers.AutomationPeer OnCreateAutomationPeer() =>
        Accessible is { } accessible ? new PulseOffice.UI.Controls.Accessibility.AccessibleSurfacePeer(this, accessible) : base.OnCreateAutomationPeer();

    public TextInputSink()
    {
        Opacity = 0;
        IsHitTestVisible = false;
        AcceptsReturn = false;
        AcceptsTab = false;
        Width = 2;
        Height = 2;
        MinWidth = 0;
        MinHeight = 0;
        Padding = new Avalonia.Thickness(0);
        BorderThickness = new Avalonia.Thickness(0);
    }
}
