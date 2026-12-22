namespace PulseOffice.Platform;

public enum MenuPlacement
{
    InTitleBar,

    SystemMenuBar,
}

public interface IWindowChrome
{
    MenuPlacement MenuPlacement { get; }

    double LeadingInset { get; }

    double TrailingInset { get; }

    bool ShowsTitleText { get; }

    bool DrawsCaptionButtons { get; }

    bool DrawsWindowShadow { get; }

    bool MoveDragTakesPointer => false;

    IWindowShadowExtents? ShadowExtents => null;

    IWindowTiledEdges? TiledEdges => null;

    IReservedChordInput? ReservedChords => null;
}

[Flags]
public enum TiledEdges
{
    None = 0,
    Top = 1,
    Right = 2,
    Bottom = 4,
    Left = 8,
}

public interface IWindowTiledEdges
{
    TiledEdges Read(nint window);
}

public readonly record struct ShadowExtents(int Left, int Right, int Top, int Bottom)
{
    private const double VisibleFrame = 1;

    public static ShadowExtents Around(double left, double right, double top, double bottom, double scaling)
    {
        int Pixels(double side) => Math.Max(0, (int)Math.Round((side - VisibleFrame) * scaling));
        return new ShadowExtents(Pixels(left), Pixels(right), Pixels(top), Pixels(bottom));
    }
}

public interface IWindowShadowExtents
{
    void Publish(nint window, ShadowExtents extents);
}

public interface IWindowChromeProvider
{
    IWindowChrome Current { get; }
}
