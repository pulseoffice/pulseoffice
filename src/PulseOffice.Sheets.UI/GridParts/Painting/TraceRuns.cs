using PulseOffice.Sheets.Addressing;

namespace PulseOffice.Sheets.UI.GridParts.Painting;

internal sealed record TraceRun(CellRange From, CellAddress To, TraceKind Kind);

internal interface ITraceRuns
{
    IReadOnlyList<TraceRun> Group(IEnumerable<TraceArrow> arrows);
}

internal sealed class TraceRuns : ITraceRuns
{
    public IReadOnlyList<TraceRun> Group(IEnumerable<TraceArrow> arrows)
    {
        ArgumentNullException.ThrowIfNull(arrows);
        var runs = new List<TraceRun>();
        foreach (var arrow in arrows.OrderBy(arrow => arrow.To).ThenBy(arrow => arrow.Kind).ThenBy(arrow => arrow.From.Column).ThenBy(arrow => arrow.From.Row))
        {
            var single = new TraceRun(new CellRange(arrow.From, arrow.From), arrow.To, arrow.Kind);
            if (runs.Count > 0 && Joined(runs[^1], single, down: true) is { } longer) runs[^1] = longer;
            else runs.Add(single);
        }

        for (var index = runs.Count - 1; index > 0; index--)
            if (Joined(runs[index - 1], runs[index], down: false) is { } wider)
            {
                runs[index - 1] = wider;
                runs.RemoveAt(index);
            }

        return runs;
    }

    private TraceRun? Joined(TraceRun first, TraceRun second, bool down)
    {
        if (first.To != second.To || first.Kind != second.Kind) return null;
        var follows = down
            ? first.From.Start.Column == second.From.Start.Column && first.From.End.Row + 1 == second.From.Start.Row
            : first.From.End.Column + 1 == second.From.Start.Column
              && first.From.Start.Row == second.From.Start.Row && first.From.End.Row == second.From.End.Row;
        return follows ? first with { From = new CellRange(first.From.Start, second.From.End) } : null;
    }
}
