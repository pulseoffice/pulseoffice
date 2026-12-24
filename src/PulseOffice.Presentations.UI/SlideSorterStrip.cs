using Avalonia;
using Avalonia.Controls;
using PulseOffice.Presentations;
using PulseOffice.UI.Theming;

namespace PulseOffice.Presentations.UI;

public sealed class SlideSorterStrip
{
    private readonly StackPanel _rows;
    private readonly SlideFrameCache<PulseOffice.UI.Controls.Panels.ViewportLazySlot> _cache = new();
    private readonly Func<Slide, Border> _build;
    private readonly Action<PulseOffice.UI.Controls.Panels.ViewportLazySlot, Slide> _present;
    private readonly Func<double> _width;
    private readonly Func<DesignTokens.Metrics, Thickness> _itemMargin;
    private readonly double _aspect;
    private readonly DeckSectionHeaders _headers;
    private readonly SlideStripLayout _layout;
    private readonly List<Control> _children = [];
    private IReadOnlyList<Control> _frames = [];

    public SlideSorterStrip(Func<DesignTokens.Metrics, Thickness> margin, Func<Slide, Border> build, DeckSectionHeaders headers, SlideStripLayout layout,
        Func<double>? width = null, Func<DesignTokens.Metrics, Thickness>? itemMargin = null, double aspect = 9.0 / 16.0, Action<PulseOffice.UI.Controls.Panels.ViewportLazySlot, Slide>? present = null)
    {
        _present = present ?? ((_, _) => { });
        _width = width ?? (() => double.NaN);
        _itemMargin = itemMargin ?? (_ => default);
        _aspect = aspect;
        _rows = new StackPanel().Sized(StackPanel.MarginProperty, margin);
        _build = build;
        _headers = headers;
        _layout = layout;
    }

    public Panel Panel => _rows;

    public int Rebuilt => _cache.Rebuilt;

    public void Update(Presentation deck, Slide? current)
    {
        var frames = _cache.Refresh(deck, current, (slide, _) => new PulseOffice.UI.Controls.Panels.ViewportLazySlot(() => _build(slide), width => width * _aspect + 8)
        {
            Width = _width(),
        }.Sized(Control.MarginProperty, _itemMargin));
        var children = new List<Control>();
        _headers.Begin();
        foreach (var item in _layout.Items(deck, current))
            children.Add(item.Header is { } header ? _headers.For(header) : frames[item.SlideIndex]);
        _headers.End();
        _frames = frames;
        for (var index = 0; index < frames.Count; index++) _present(frames[index], deck.Slides[index]);

        if (_children.Count == children.Count && _children.Zip(children).All(pair => ReferenceEquals(pair.First, pair.Second))) return;
        _children.Clear();
        _children.AddRange(children);
        foreach (var row in _rows.Children.OfType<WrapPanel>()) row.Children.Clear();
        _rows.Children.Clear();
        var slideFrames = frames.ToHashSet(ReferenceEqualityComparer.Instance);
        WrapPanel? open = null;
        foreach (var child in children)
        {
            if (child is PulseOffice.UI.Controls.Panels.ViewportLazySlot frame && slideFrames.Contains(frame))
            {
                if (open is null)
                {
                    open = new WrapPanel();
                    _rows.Children.Add(open);
                }
                open.Children.Add(frame);
                continue;
            }
            open = null;
            _rows.Children.Add(child);
        }
    }

    public IReadOnlyList<Control> Frames => _frames;
}
