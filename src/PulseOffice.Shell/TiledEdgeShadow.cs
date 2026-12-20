using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Chrome;
using Avalonia.Threading;
using PulseOffice.Platform;
using PulseOffice.UI.Controls;

namespace PulseOffice.Shell;

public sealed class TiledEdgeShadow
{
    private readonly Window _window;
    private readonly IWindowTiledEdges _edges;
    private WindowDrawnDecorations? _decorations;
    private Thickness _full;
    private TiledEdges _shown;
    private bool _pending;

    public TiledEdgeShadow(Window window, IWindowTiledEdges edges)
    {
        _window = window ?? throw new ArgumentNullException(nameof(window));
        _edges = edges ?? throw new ArgumentNullException(nameof(edges));
        window.PositionChanged += (_, _) => Schedule();
        window.PropertyChanged += (_, e) =>
        {
            if (e.Property == Window.ClientSizeProperty || e.Property == Window.WindowStateProperty) Schedule();
        };
        window.Opened += (_, _) => Schedule();
    }

    public TiledEdges Shown => _shown;

    public Thickness Shadow(Thickness full, TiledEdges tiled) =>
        new(tiled.HasFlag(TiledEdges.Left) ? 0 : full.Left, tiled.HasFlag(TiledEdges.Top) ? 0 : full.Top,
            tiled.HasFlag(TiledEdges.Right) ? 0 : full.Right, tiled.HasFlag(TiledEdges.Bottom) ? 0 : full.Bottom);

    public void Bind(WindowDrawnDecorations decorations)
    {
        ArgumentNullException.ThrowIfNull(decorations);
        _decorations = decorations;
        _full = decorations.DefaultShadowThickness;
        _shown = TiledEdges.None;
        Schedule();
    }

    private void Schedule()
    {
        if (_pending) return;
        _pending = true;
        Dispatcher.UIThread.Post(Update, DispatcherPriority.Background);
    }

    private void Update()
    {
        _pending = false;
        if (_decorations is not { } decorations || _window.TryGetPlatformHandle() is not { HandleDescriptor: "XID" } handle) return;
        var tiled = _window.WindowState == WindowState.Normal ? _edges.Read(handle.Handle) : TiledEdges.None;
        if (tiled == _shown) return;
        _shown = tiled;
        decorations.SetValue(WindowDrawnDecorations.DefaultShadowThicknessProperty, Shadow(_full, tiled));
    }
}
