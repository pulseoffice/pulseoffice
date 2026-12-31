namespace PulseOffice.Sheets.Addressing;

public sealed record AlignedAreas(IReadOnlyList<IndexSpan> Rows, IReadOnlyList<IndexSpan> Columns)
{
    public int RowCount => Rows.Sum(span => span.Length);

    public int ColumnCount => Columns.Sum(span => span.Length);

    public IEnumerable<(CellRange Area, CellAddress Offset)> Placed()
    {
        var top = 0;
        foreach (var rows in Rows)
        {
            var left = 0;
            foreach (var columns in Columns)
            {
                yield return (Area(rows, columns), new CellAddress(top, left));
                left += columns.Length;
            }
            top += rows.Length;
        }
    }

    public IReadOnlyList<CellRange> Origins(CellRange compact)
    {
        var rows = Sources(Rows, compact.Start.Row, compact.End.Row);
        var columns = Sources(Columns, compact.Start.Column, compact.End.Column);
        return [.. rows.SelectMany(row => columns.Select(column => Area(row, column)))];
    }

    private IReadOnlyList<IndexSpan> Sources(IReadOnlyList<IndexSpan> spans, int first, int last)
    {
        var sources = new List<IndexSpan>();
        var offset = 0;
        foreach (var span in spans)
        {
            var from = Math.Max(first, offset);
            var to = Math.Min(last, offset + span.Length - 1);
            if (from <= to) sources.Add(new IndexSpan(span.First + from - offset, span.First + to - offset));
            offset += span.Length;
        }
        return sources;
    }

    private CellRange Area(IndexSpan rows, IndexSpan columns) =>
        new(new CellAddress(rows.First, columns.First), new CellAddress(rows.Last, columns.Last));
}

public interface IRangeAreas
{
    CellRange? Inside(CellRange range, CellRange area);

    IReadOnlyList<CellRange> Without(IReadOnlyList<CellRange> areas, CellRange removed);

    IReadOnlyList<CellRange> Disjoint(IReadOnlyList<CellRange> areas);

    IReadOnlyList<CellRange> Covering(IEnumerable<CellAddress> cells);

    IReadOnlyList<IndexSpan> Spans(IEnumerable<IndexSpan> spans, bool joinsNeighbours = true);

    AlignedAreas? Aligned(IReadOnlyList<CellRange> areas);
}

public sealed class RangeAreas : IRangeAreas
{
    public CellRange? Inside(CellRange range, CellRange area)
    {
        if (!range.IntersectsWith(area)) return null;
        return new CellRange(
            new CellAddress(Math.Max(range.Start.Row, area.Start.Row), Math.Max(range.Start.Column, area.Start.Column)),
            new CellAddress(Math.Min(range.End.Row, area.End.Row), Math.Min(range.End.Column, area.End.Column)));
    }

    public IReadOnlyList<CellRange> Without(IReadOnlyList<CellRange> areas, CellRange removed)
    {
        ArgumentNullException.ThrowIfNull(areas);
        return [.. areas.SelectMany(area => Outside(area, removed))];
    }

    public IReadOnlyList<CellRange> Disjoint(IReadOnlyList<CellRange> areas)
    {
        ArgumentNullException.ThrowIfNull(areas);
        if (areas.Count < 2 || !Overlap(areas)) return areas;

        var distinct = new List<CellRange>();
        foreach (var area in areas)
        {
            IReadOnlyList<CellRange> fresh = [area];
            foreach (var known in distinct)
            {
                if (fresh.Count == 0) break;
                if (known.IntersectsWith(area)) fresh = Without(fresh, known);
            }
            distinct.AddRange(fresh);
        }
        return distinct;
    }

    public IReadOnlyList<CellRange> Covering(IEnumerable<CellAddress> cells)
    {
        ArgumentNullException.ThrowIfNull(cells);
        var areas = new List<CellRange>();
        var open = new Dictionary<IndexSpan, CellRange>();
        var previousRow = -1;
        foreach (var row in cells.Distinct().GroupBy(cell => cell.Row).OrderBy(group => group.Key))
        {
            var continued = new Dictionary<IndexSpan, CellRange>();
            foreach (var span in Spans(row.Select(cell => new IndexSpan(cell.Column, cell.Column))))
            {
                var top = row.Key == previousRow + 1 && open.Remove(span, out var above) ? above.Start.Row : row.Key;
                continued[span] = new CellRange(new CellAddress(top, span.First), new CellAddress(row.Key, span.Last));
            }
            areas.AddRange(open.Values);
            open = continued;
            previousRow = row.Key;
        }
        areas.AddRange(open.Values);
        return [.. areas.OrderBy(area => area.Start.Row).ThenBy(area => area.Start.Column)];
    }

    public IReadOnlyList<IndexSpan> Spans(IEnumerable<IndexSpan> spans, bool joinsNeighbours = true)
    {
        ArgumentNullException.ThrowIfNull(spans);
        var merged = new List<IndexSpan>();
        foreach (var span in spans.OrderBy(span => span.First))
        {
            if (merged.Count > 0 && span.First <= merged[^1].Last + (joinsNeighbours ? 1 : 0))
                merged[^1] = new IndexSpan(merged[^1].First, Math.Max(merged[^1].Last, span.Last));
            else merged.Add(span);
        }
        return merged;
    }

    public AlignedAreas? Aligned(IReadOnlyList<CellRange> areas)
    {
        ArgumentNullException.ThrowIfNull(areas);
        var rows = areas.Select(area => new IndexSpan(area.Start.Row, area.End.Row)).Distinct().OrderBy(span => span.First).ToList();
        var columns = areas.Select(area => new IndexSpan(area.Start.Column, area.End.Column)).Distinct().OrderBy(span => span.First).ToList();
        if (Touching(rows) || Touching(columns)) return null;
        return areas.Count == (long)rows.Count * columns.Count && areas.Distinct().Count() == areas.Count ? new AlignedAreas(rows, columns) : null;
    }

    private IReadOnlyList<CellRange> Outside(CellRange range, CellRange area)
    {
        if (Inside(range, area) is not { } core) return [range];

        var pieces = new List<CellRange>();
        if (range.Start.Row < core.Start.Row)
            pieces.Add(new CellRange(range.Start, new CellAddress(core.Start.Row - 1, range.End.Column)));
        if (range.Start.Column < core.Start.Column)
            pieces.Add(new CellRange(new CellAddress(core.Start.Row, range.Start.Column), new CellAddress(core.End.Row, core.Start.Column - 1)));
        if (core.End.Column < range.End.Column)
            pieces.Add(new CellRange(new CellAddress(core.Start.Row, core.End.Column + 1), new CellAddress(core.End.Row, range.End.Column)));
        if (core.End.Row < range.End.Row)
            pieces.Add(new CellRange(new CellAddress(core.End.Row + 1, range.Start.Column), range.End));
        return pieces;
    }

    private bool Overlap(IReadOnlyList<CellRange> areas)
    {
        var open = new List<CellRange>();
        foreach (var area in areas.OrderBy(area => area.Start.Row))
        {
            open.RemoveAll(known => known.End.Row < area.Start.Row);
            if (open.Any(known => known.IntersectsWith(area))) return true;
            open.Add(area);
        }
        return false;
    }

    private bool Touching(IReadOnlyList<IndexSpan> spans) =>
        spans.Zip(spans.Skip(1)).Any(pair => pair.Second.First <= pair.First.Last);
}
