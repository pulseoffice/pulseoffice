using PulseOffice.Sheets.Addressing;

namespace PulseOffice.Sheets.UI;

public interface ILedgerFindScope
{
    IReadOnlyList<CellRange>? For(IReadOnlyList<CellRange> areas, bool unrestricted);

    void Landed(CellAddress? address);
}

public sealed class LedgerFindScope : ILedgerFindScope
{
    private IReadOnlyList<CellRange>? _scope;
    private CellAddress? _landed;

    public IReadOnlyList<CellRange>? For(IReadOnlyList<CellRange> areas, bool unrestricted)
    {
        if (unrestricted)
        {
            _scope = null;
            _landed = null;
            return null;
        }

        ArgumentNullException.ThrowIfNull(areas);
        var selection = areas[^1];
        if (areas.Count > 1 || !selection.IsSingleCell)
        {
            _scope = areas;
            _landed = null;
            return areas;
        }

        if (_scope is { } kept && _landed == selection.Start && kept.Any(area => area.Contains(selection.Start))) return kept;
        _scope = null;
        _landed = null;
        return null;
    }

    public void Landed(CellAddress? address)
    {
        if (_scope is not null) _landed = address;
    }
}
