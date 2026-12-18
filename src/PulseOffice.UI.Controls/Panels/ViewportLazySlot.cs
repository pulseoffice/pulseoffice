using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

namespace PulseOffice.UI.Controls.Panels;

public sealed class ViewportLazySlot : Decorator
{
    private readonly Func<Control> _build;
    private readonly Func<double, double> _estimate;
    private Control? _content;

    public ViewportLazySlot(Func<Control> build, Func<double, double> estimate)
    {
        ArgumentNullException.ThrowIfNull(build);
        ArgumentNullException.ThrowIfNull(estimate);
        _build = build;
        _estimate = estimate;
        EffectiveViewportChanged += OnEffectiveViewportChanged;
    }

    public event EventHandler? Realized;

    public bool IsRealized => Child is not null;

    public Control Content => _content ??= _build();

    public void Realize()
    {
        if (Child is not null) return;
        EffectiveViewportChanged -= OnEffectiveViewportChanged;
        Child = Content;
        Realized?.Invoke(this, EventArgs.Empty);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        if (Child is not null) return base.MeasureOverride(availableSize);
        var width = double.IsFinite(Width) ? Width : double.IsFinite(availableSize.Width) ? availableSize.Width : 0;
        return new Size(width, Math.Max(1, _estimate(width)));
    }

    private void OnEffectiveViewportChanged(object? sender, EffectiveViewportChangedEventArgs e)
    {
        var viewport = e.EffectiveViewport;
        if (viewport.Width <= 0 && viewport.Height <= 0) return;
        if (viewport.Intersects(new Rect(Bounds.Size).Inflate(Math.Max(Bounds.Height, 1) * 2))) Realize();
    }
}
