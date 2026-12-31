using PulseOffice.Documents.Layout.Tree;

namespace PulseOffice.Documents.Layout.Queries;

public interface ILineOffsets
{
    double XOf(LineBox line, int offset);

    IReadOnlyList<(double Left, double Right)> BandsOf(LineBox line, int from, int to);

    int OffsetAt(LineBox line, double x);

    int StartOf(LineBox line);

    (int Start, int End)? SpanBetween(LineBox line, double left, double right);

    int EndOf(LineBox line);
}

public sealed class LineOffsets(PulseOffice.Text.Rich.ITextClusters clusters) : ILineOffsets
{
    public double XOf(LineBox line, int offset)
    {
        var composed = line.Line;
        var runs = composed.Runs;
        var x = composed.Origin;
        for (var index = 0; index < runs.Count; index++)
        {
            var run = runs[index];
            if (run.SourceLength == 0)
            {
                if (run.ObjectId is not null && run.SourceOffset == offset && !run.RightToLeft) x = run.X + run.Width;
                continue;
            }
            if (offset < run.SourceOffset) return line.Left + run.X;
            var end = run.SourceOffset + run.SourceLength;
            if (offset <= end)
            {
                var left = Edge(run, offset - run.SourceOffset);
                return line.Left + (offset == end && !run.RightToLeft ? AfterCitations(runs, index, left) : left);
            }
            x = run.RightToLeft ? run.X : run.X + run.Width;
        }
        return line.Left + x;
    }

    public IReadOnlyList<(double Left, double Right)> BandsOf(LineBox line, int from, int to)
    {
        if (to <= from) return [];
        if (!line.Line.Runs.Any(run => run.RightToLeft)) return [(XOf(line, from), XOf(line, to))];

        var bands = new List<(double Left, double Right)>();
        foreach (var run in line.Line.Runs.Where(run => run.SourceLength > 0).OrderBy(run => run.X))
        {
            var start = Math.Max(from, run.SourceOffset);
            var end = Math.Min(to, run.SourceOffset + run.SourceLength);
            if (end <= start) continue;

            var first = line.Left + Edge(run, start - run.SourceOffset);
            var second = line.Left + Edge(run, end - run.SourceOffset);
            var (left, right) = (Math.Min(first, second), Math.Max(first, second));
            if (bands.Count > 0 && left - bands[^1].Right < TouchingBands) bands[^1] = (bands[^1].Left, Math.Max(bands[^1].Right, right));
            else bands.Add((left, right));
        }

        return bands;
    }

    private const double TouchingBands = 0.5;

    private double Edge(GlyphRun run, int count)
    {
        var advance = run.IsWideLetter && count > 0 ? run.Width : 0.0;
        for (var i = 0; !run.IsWideLetter && i < count && i < run.Advances.Count; i++) advance += run.Advances[i];
        return run.RightToLeft ? run.X + run.Width - advance : run.X + advance;
    }

    private double AfterCitations(IReadOnlyList<GlyphRun> runs, int index, double left)
    {
        for (var next = index + 1; next < runs.Count && runs[next] is { SourceLength: 0 } inline && (inline.NoteId is not null || inline.ObjectId is not null); next++)
            left = runs[next].X + runs[next].Width;
        return left;
    }

    public int OffsetAt(LineBox line, double x)
    {
        var local = x - line.Left;
        var last = EndOf(line);
        var text = line.Line.Runs.Where(run => run.SourceLength > 0).ToList();
        if (text.Count == 0) return line.Line.Start;
        if (!line.Line.Bidirectional) return Within(text, local, last) ?? Math.Max(line.Line.Start, last);
        var visual = text.OrderBy(run => run.X).ToList();
        if (local <= visual[0].X) return Math.Min(Leading(visual[0]), last);
        foreach (var run in visual)
        {
            if (local < run.X + run.Width) return Within([run], local, last) ?? Math.Min(Trailing(run), last);
        }
        return Math.Max(line.Line.Start, Math.Min(Trailing(visual[^1]), last));
    }

    private int Leading(GlyphRun run) => run.RightToLeft ? run.SourceOffset + run.SourceLength : run.SourceOffset;

    private int Trailing(GlyphRun run) => run.RightToLeft ? run.SourceOffset : run.SourceOffset + run.SourceLength;

    private int? Within(IReadOnlyList<GlyphRun> runs, double local, int last)
    {
        if (!runs[0].RightToLeft && local <= runs[0].X) return runs[0].SourceOffset;
        foreach (var run in runs)
        {
            var count = Math.Min(run.Advances.Count, run.Text.Length);
            var position = run.RightToLeft ? run.X + run.Width - local : local - run.X;
            var left = 0.0;
            if (run.IsWideLetter)
            {
                if (position < run.Width / 2) return Math.Min(run.SourceOffset, last);
                if (run.RightToLeft) return Math.Min(run.SourceOffset + 1, last);
                continue;
            }
            for (var i = 0; i < count;)
            {
                var next = Math.Min(count, Math.Max(i + 1, clusters.Next(run.Text, i)));
                var width = 0.0;
                for (var j = i; j < next; j++) width += run.Advances[j];
                if (position < left + width / 2) return Math.Min(run.SourceOffset + i, last);
                left += width;
                i = next;
            }
            for (var i = count; i < run.Advances.Count; i++)
            {
                var advance = run.Advances[i];
                if (position < left + advance / 2) return Math.Min(run.SourceOffset + i, last);
                left += advance;
            }
            if (run.RightToLeft) return Math.Min(run.SourceOffset + count, last);
        }
        return null;
    }

    public int StartOf(LineBox line) => line.Line.Start;

    public (int Start, int End)? SpanBetween(LineBox line, double left, double right)
    {
        var from = Math.Min(left, right) - line.Left;
        var to = Math.Max(left, right) - line.Left;
        var last = EndOf(line);
        int? start = null;
        var end = 0;
        foreach (var run in line.Line.Runs.Where(run => run.SourceLength > 0))
        {
            var x = run.RightToLeft ? run.X + run.Width : run.X;
            for (var i = 0; i < run.Advances.Count && i < run.SourceLength; i++)
            {
                var advance = run.IsWideLetter ? run.Width : run.Advances[i];
                var offset = run.SourceOffset + i;
                var glyphLeft = run.RightToLeft ? x - advance : x;
                if (offset < last && Intersects(glyphLeft, glyphLeft + advance, from, to))
                {
                    start = Math.Min(start ?? offset, offset);
                    end = Math.Max(end, offset + 1);
                }
                x = run.RightToLeft ? x - advance : x + advance;
            }
        }
        return start is { } first ? (first, end) : null;
    }

    private bool Intersects(double glyphLeft, double glyphRight, double from, double to) =>
        from == to ? glyphLeft <= from && from < glyphRight : glyphLeft < to && glyphRight > from;

    public int EndOf(LineBox line)
    {
        var composed = line.Line;
        if (composed.Forced) return Math.Max(composed.Start, composed.End - 1);
        if (composed.IsLast) return composed.End;
        var run = composed.Runs.LastOrDefault(candidate => candidate.SourceLength > 0);
        var trailing = run is not null && run.SourceOffset + run.Text.Length == composed.End && run.Text.EndsWith(' ');
        return Math.Max(composed.Start, composed.End - (trailing ? 1 : 0));
    }
}
