using Avalonia.Media;
using PulseOffice.UI.Theming;

namespace PulseOffice.Sheets.UI.GridParts.Painting;

internal enum CellInkOrigin
{
    Automatic,
    Link,
    Chosen,
}

internal interface ICellInk
{
    Color Readable(Color wanted, CellInkOrigin origin, Color sheet, IReadOnlyList<Color> painted);
}

internal sealed class CellInk(IColorContrast contrast) : ICellInk
{
    public const double TextContrast = 4.5;

    private const int Capacity = 1024;

    private readonly Dictionary<(Color Wanted, Color Background), Color> _tinted = [];

    public Color Readable(Color wanted, CellInkOrigin origin, Color sheet, IReadOnlyList<Color> painted)
    {
        ArgumentNullException.ThrowIfNull(painted);

        if (origin == CellInkOrigin.Chosen)
            return painted.Count > 0 || sheet == Colors.White ? wanted : Tinted(wanted, sheet);

        if (painted.Count == 0) return wanted;
        if (Weakest(wanted, painted) >= TextContrast) return wanted;
        if (origin == CellInkOrigin.Link && painted.Count == 1) return Tinted(wanted, painted[0]);

        return Weakest(Colors.Black, painted) >= Weakest(Colors.White, painted) ? Colors.Black : Colors.White;
    }

    private Color Tinted(Color wanted, Color background)
    {
        if (_tinted.TryGetValue((wanted, background), out var known)) return known;
        if (_tinted.Count >= Capacity) _tinted.Clear();
        return _tinted[(wanted, background)] = contrast.Readable(wanted, [background], TextContrast);
    }

    private double Weakest(Color ink, IReadOnlyList<Color> painted) => painted.Min(color => contrast.Ratio(ink, color));
}
