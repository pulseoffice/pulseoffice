using PulseOffice.Presentations;
using PulseOffice.UI.Controls.Panels;

namespace PulseOffice.Presentations.UI;

internal sealed class LazySlideTile
{
    private SlideTile? _tile;

    public LazySlideTile(Slide slide, Func<SlideTile> build, Func<double, double> estimate)
    {
        Slide = slide;
        Slot = new ViewportLazySlot(() => (_tile ??= build()).Frame, estimate);
    }

    public Slide Slide { get; }

    public ViewportLazySlot Slot { get; }

    public SlideTile? Built => _tile;

    public SlideTile Tile
    {
        get
        {
            Slot.Realize();
            return _tile!;
        }
    }
}
