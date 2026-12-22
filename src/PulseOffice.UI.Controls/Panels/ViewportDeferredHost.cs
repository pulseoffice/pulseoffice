using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

namespace PulseOffice.UI.Controls.Panels;

public sealed class ViewportDeferredHost : Decorator
{
    private readonly Func<Control> _build;
    private readonly double _aspect;
    private const double RealizeReach = 1;
    private const double ReleaseReach = 4;
    private readonly bool _owned;
    private Control? _content;
    private Size? _lastSize;

    public ViewportDeferredHost(Control content, double aspect)
        : this(() => content, aspect)
    {
        ArgumentNullException.ThrowIfNull(content);
        _content = content;
        _owned = false;
    }

    public ViewportDeferredHost(Func<Control> build, double aspect)
    {
        ArgumentNullException.ThrowIfNull(build);
        _build = build;
        _owned = true;
        _aspect = aspect > 0 && double.IsFinite(aspect) ? aspect : 1;
        EffectiveViewportChanged += OnEffectiveViewportChanged;
    }

    public bool IsRealized => Child is not null;

    public Control Content => _content ??= _build();

    public void Realize()
    {
        if (Child is not null) return;
        Child = Content;
    }

    public void Release()
    {
        if (Child is null || !_owned) return;
        _lastSize = Bounds.Size;
        Child = null;
        _content = null;
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        if (Child is not null) return base.MeasureOverride(availableSize);
        var width = double.IsFinite(availableSize.Width) ? availableSize.Width : 0;
        return _lastSize is { } last && Math.Abs(last.Width - width) < 0.5 ? last : new Size(width, width * _aspect);
    }

    private void OnEffectiveViewportChanged(object? sender, EffectiveViewportChangedEventArgs e)
    {
        var viewport = e.EffectiveViewport;
        if (viewport.Width <= 0 && viewport.Height <= 0) return;
        var reach = Math.Max(Bounds.Height, 1);
        var own = new Rect(Bounds.Size);
        if (viewport.Intersects(own.Inflate(reach * RealizeReach))) Realize();
        else if (!viewport.Intersects(own.Inflate(reach * ReleaseReach))) Release();
    }
}
