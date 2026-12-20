using PulseOffice.Platform;

namespace PulseOffice.Platform.Linux;

public sealed class LinuxWindowChrome : IWindowChrome
{
    public MenuPlacement MenuPlacement => MenuPlacement.InTitleBar;

    public double LeadingInset => 8;

    public double TrailingInset => 0;

    public bool ShowsTitleText => true;

    public bool DrawsCaptionButtons => true;

    public bool DrawsWindowShadow => true;

    public bool MoveDragTakesPointer => true;

    public IWindowShadowExtents? ShadowExtents { get; } = new X11WindowShadowExtents();

    public IWindowTiledEdges? TiledEdges { get; } = new X11WindowTiledEdges(new GtkEdgeConstraints());
}
