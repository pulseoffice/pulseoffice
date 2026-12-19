using Avalonia;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Text.Spelling;

namespace PulseOffice.Sheets.UI.GridParts;

public sealed record SheetSpellingHit(CellAddress Address, WordSpan Word);

internal sealed class SpellingMarkSpans
{
    private readonly List<(Rect Area, SheetSpellingHit Hit)> _spans = [];

    public void Clear() => _spans.Clear();

    public void Add(Rect area, CellAddress address, WordSpan word) => _spans.Add((area, new SheetSpellingHit(address, word)));

    public SheetSpellingHit? At(Point point)
    {
        for (var index = _spans.Count - 1; index >= 0; index--)
            if (_spans[index].Area.Contains(point)) return _spans[index].Hit;
        return null;
    }
}
