using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

namespace PulseOffice.UI.Controls.Panels;

public sealed class ViewportDeferredHost : Decorator
{
    private readonly Func<Control> _build;
    private readonly double _aspect;
    private Control? _content;

    public ViewportDeferredHost(Control content, double aspect)
        : this(() => content, aspect)
    {
        ArgumentNullException.ThrowIfNull(content);
        _content = content;
    }

    public ViewportDeferredHost(Func<Control> build, double aspect)
    {
        ArgumentNullException.ThrowIfNull(build);
        _build = build;
        _aspect = aspect > 0 && double.IsFinite(aspect) ? aspect : 1;
        EffectiveViewportChanged += OnEffectiveViewportChanged;
    }

    public bool IsRealized => Child is not null;

    public Control Content => _content ??= _build();

    public void Realize()
    {
        if (Child is not null) return;
        EffectiveViewportChanged -= OnEffectiveViewportChanged;
        Child = Content;
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        if (Child is not null) return base.MeasureOverride(availableSize);
        var width = double.IsFinite(availableSize.Width) ? availableSize.Width : 0;
        return new Size(width, width * _aspect);
    }

    private void OnEffectiveViewportChanged(object? sender, EffectiveViewportChangedEventArgs e)
    {
        var viewport = e.EffectiveViewport;
        if (viewport.Width <= 0 && viewport.Height <= 0) return;
        if (viewport.Intersects(new Rect(Bounds.Size).Inflate(Math.Max(Bounds.Height, 1)))) Realize();
    }
}
