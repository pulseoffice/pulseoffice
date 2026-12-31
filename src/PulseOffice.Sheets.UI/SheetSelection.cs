using PulseOffice.Sheets.Addressing;

namespace PulseOffice.Sheets.UI;

public sealed class SheetSelection(IRangeAreas? geometry = null)
{
    private readonly IRangeAreas _geometry = geometry ?? new RangeAreas();
    private readonly List<CellRange> _others = [];
    private int _place;
    private CellAddress _anchor = CellAddress.First;
    private CellAddress _corner = CellAddress.First;
    private CellAddress _active = CellAddress.First;
    private int? _rowEntryColumn;
    private bool _placing;
    private IReadOnlyList<CellRange>? _areas;
    private IReadOnlyList<CellRange>? _distinct;

    public CellAddress Active => _active;

    public CellAddress Corner => _corner;

    public CellRange Range => new(_anchor, _corner);

    public IReadOnlyList<CellRange> Areas => _areas ??= [.. _others.Take(_place), Range, .. _others.Skip(_place)];

    public IReadOnlyList<CellRange> OtherAreas => _others;

    public IReadOnlyList<CellRange> DistinctAreas => _distinct ??= _geometry.Disjoint(Areas);

    public bool HasSeveralAreas => _others.Count > 0;

    public bool IsSingleCell => !HasSeveralAreas && Range.IsSingleCell;

    public bool IsAdding { get; private set; }

    public event EventHandler? Changed;

    public event EventHandler? AddingChanged;

    public bool Contains(CellAddress address) => Areas.Any(area => area.Contains(address));

    public bool Contains(CellRange range) => Areas.Any(area => area.Contains(range.Start) && area.Contains(range.End));

    public void SetAdding(bool adding)
    {
        if (IsAdding == adding) return;
        IsAdding = adding;
        _placing = false;
        AddingChanged?.Invoke(this, EventArgs.Empty);
    }

    public void MoveTo(CellAddress address)
    {
        _rowEntryColumn = null;
        Place(address);
    }

    public void Navigate(CellAddress address)
    {
        if (!IsAdding || !address.IsValid)
        {
            MoveTo(address);
            return;
        }

        if (!_placing) KeepAndBegin();
        _placing = true;
        Start(address, address);
    }

    public void AddFrom(CellAddress address)
    {
        if (!address.IsValid) return;
        KeepAndBegin();
        Start(address, address);
    }

    public void AddRow(int row)
    {
        KeepAndBegin();
        Start(new CellAddress(row, 0), new CellAddress(row, CellAddress.MaxColumns - 1));
    }

    public void AddColumn(int column)
    {
        KeepAndBegin();
        Start(new CellAddress(0, column), new CellAddress(CellAddress.MaxRows - 1, column));
    }

    private void KeepAndBegin()
    {
        _others.Insert(_place, Range);
        _place = _others.Count;
        _placing = false;
    }

    public void TakeAway(IReadOnlyList<CellRange> from, CellRange removed)
    {
        ArgumentNullException.ThrowIfNull(from);
        var rest = _geometry.Without(from, removed);
        Settle(rest.Count > 0 ? rest : [CellRange.Single(removed.Start)], _active);
    }

    public void SelectAreas(IReadOnlyList<CellRange> areas, CellAddress? active = null)
    {
        ArgumentNullException.ThrowIfNull(areas);
        if (areas.Count == 0) return;
        SetAdding(false);
        Settle(areas, active ?? areas[0].Start);
    }

    public void KeepCurrentArea()
    {
        DropOthers();
        Forget();
    }

    private void Settle(IReadOnlyList<CellRange> areas, CellAddress active)
    {
        var current = 0;
        while (current < areas.Count && !areas[current].Contains(active)) current++;
        if (current == areas.Count) current = areas.Count - 1;

        _others.Clear();
        _others.AddRange(areas.Where((_, index) => index != current));
        _place = current;
        _rowEntryColumn = null;
        (_anchor, _corner) = Corners(areas[current], active);
        _active = areas[current].Contains(active) ? active : areas[current].Start;
        Raise();
    }

    private (CellAddress Anchor, CellAddress Corner) Corners(CellRange area, CellAddress active)
    {
        var atCorner = (active.Row == area.Start.Row || active.Row == area.End.Row)
            && (active.Column == area.Start.Column || active.Column == area.End.Column);
        return atCorner
            ? (active, new CellAddress(
                active.Row == area.Start.Row ? area.End.Row : area.Start.Row,
                active.Column == area.Start.Column ? area.End.Column : area.Start.Column))
            : (area.Start, area.End);
    }

    private void Start(CellAddress anchor, CellAddress corner)
    {
        _rowEntryColumn = null;
        _anchor = anchor;
        _corner = corner;
        _active = anchor;
        Raise();
    }

    private void Place(CellAddress address)
    {
        if (!address.IsValid) return;

        SetAdding(false);
        DropOthers();
        _anchor = address;
        _corner = address;
        _active = address;
        Raise();
    }

    private void DropOthers()
    {
        _others.Clear();
        _place = 0;
    }

    private void Raise()
    {
        Forget();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void Forget()
    {
        _areas = null;
        _distinct = null;
    }

    public void ExtendTo(CellAddress address)
    {
        if (!address.IsValid) return;

        _placing = false;
        _corner = address;
        Raise();
    }

    public void Move(int rowDelta, int columnDelta, bool extend)
    {
        var from = extend ? _corner : _active;
        var target = new CellAddress(
            Math.Clamp(from.Row + rowDelta, 0, CellAddress.MaxRows - 1),
            Math.Clamp(from.Column + columnDelta, 0, CellAddress.MaxColumns - 1));

        if (extend) ExtendTo(target);
        else MoveTo(target);
    }

    public void SelectRow(int row)
    {
        SetAdding(false);
        DropOthers();
        Start(new CellAddress(row, 0), new CellAddress(row, CellAddress.MaxColumns - 1));
    }

    public void ExtendToRow(int row)
    {
        if (row < 0 || row >= CellAddress.MaxRows) return;
        _placing = false;

        _anchor = new CellAddress(_anchor.Row, 0);
        _corner = new CellAddress(row, CellAddress.MaxColumns - 1);
        _active = new CellAddress(_active.Row, 0);
        Raise();
    }

    public void ExtendToColumn(int column)
    {
        if (column < 0 || column >= CellAddress.MaxColumns) return;
        _placing = false;

        _anchor = new CellAddress(0, _anchor.Column);
        _corner = new CellAddress(CellAddress.MaxRows - 1, column);
        _active = new CellAddress(0, _active.Column);
        Raise();
    }

    public void SelectColumn(int column)
    {
        SetAdding(false);
        DropOthers();
        Start(new CellAddress(0, column), new CellAddress(CellAddress.MaxRows - 1, column));
    }

    public void Advance(bool byRow, bool backwards)
    {
        if (IsSingleCell)
        {
            AdvanceSingle(byRow, backwards);
            return;
        }

        var range = Range;
        var rows = range.RowCount;
        var row = _active.Row - range.Start.Row;
        var column = _active.Column - range.Start.Column;
        var index = (byRow ? (long)column * rows + row : (long)row * range.ColumnCount + column) + (backwards ? -1 : 1);

        if (HasSeveralAreas && (index < 0 || index >= range.CellCount))
        {
            TurnTo(backwards);
            return;
        }

        index = (index + range.CellCount) % range.CellCount;
        _active = byRow
            ? new CellAddress(range.Start.Row + (int)(index % rows), range.Start.Column + (int)(index / rows))
            : new CellAddress(range.Start.Row + (int)(index / range.ColumnCount), range.Start.Column + (int)(index % range.ColumnCount));
        Raise();
    }

    private void TurnTo(bool backwards)
    {
        var all = Areas;
        var turned = (_place + (backwards ? -1 : 1) + all.Count) % all.Count;
        var next = all[turned];
        _others.Clear();
        _others.AddRange(all.Where((_, index) => index != turned));
        _place = turned;
        (_anchor, _corner) = (next.Start, next.End);
        _active = backwards ? next.End : next.Start;
        Raise();
    }

    public void AdvanceTo(CellAddress target, bool byRow, bool backwards)
    {
        var entryColumn = _rowEntryColumn;
        if (byRow) entryColumn = null;
        else if (!backwards) entryColumn ??= _active.Column;
        Place(target);
        _rowEntryColumn = entryColumn;
    }

    public CellAddress? RowEntryReturn(bool byRow, bool backwards) =>
        byRow && !backwards && _rowEntryColumn is { } column
            ? new CellAddress(Math.Min(_active.Row + 1, CellAddress.MaxRows - 1), column)
            : null;

    private void AdvanceSingle(bool byRow, bool backwards)
    {
        var target = RowEntryReturn(byRow, backwards) ?? new CellAddress(
                Math.Clamp(_active.Row + (byRow ? (backwards ? -1 : 1) : 0), 0, CellAddress.MaxRows - 1),
                Math.Clamp(_active.Column + (byRow ? 0 : (backwards ? -1 : 1)), 0, CellAddress.MaxColumns - 1));
        AdvanceTo(target, byRow, backwards);
    }
}
