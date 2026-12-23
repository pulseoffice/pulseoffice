using PulseOffice.Document.Comparison;
using PulseOffice.Documents.Blocks;

namespace PulseOffice.Documents.Revisions;

public sealed record ParagraphStretch(int OldStart, int NewStart, IReadOnlyList<int> Deleted, IReadOnlyList<int> Inserted, bool Paired, bool Equal);

public interface IParagraphAlignment
{
    IReadOnlyList<ParagraphStretch> Align(IReadOnlyList<ParagraphBlock> before, IReadOnlyList<ParagraphBlock> after);
}

public sealed class ParagraphAlignment(ISequenceDiff diff, ITextTokens tokens) : IParagraphAlignment
{
    private const double Threshold = 0.5;

    public IReadOnlyList<ParagraphStretch> Align(IReadOnlyList<ParagraphBlock> before, IReadOnlyList<ParagraphBlock> after)
    {
        var steps = diff.Compare(before.Select(paragraph => paragraph.Text).ToList(), after.Select(paragraph => paragraph.Text).ToList(), StringComparer.Ordinal);
        var result = new List<ParagraphStretch>();
        var deleted = new List<int>();
        var inserted = new List<int>();
        var oldAt = 0;
        var newAt = 0;
        foreach (var step in steps)
        {
            switch (step.Operation)
            {
                case DiffOperation.Equal:
                    Flush(before, after, deleted, inserted, oldAt - deleted.Count, newAt - inserted.Count, result);
                    result.Add(new ParagraphStretch(step.OldIndex, step.NewIndex, [step.OldIndex], [step.NewIndex], true, true));
                    oldAt = step.OldIndex + 1;
                    newAt = step.NewIndex + 1;
                    break;
                case DiffOperation.Deleted:
                    deleted.Add(step.OldIndex);
                    oldAt = step.OldIndex + 1;
                    break;
                default:
                    inserted.Add(step.NewIndex);
                    newAt = step.NewIndex + 1;
                    break;
            }
        }
        Flush(before, after, deleted, inserted, oldAt - deleted.Count, newAt - inserted.Count, result);
        return result;
    }

    private void Flush(IReadOnlyList<ParagraphBlock> before, IReadOnlyList<ParagraphBlock> after, List<int> deleted, List<int> inserted, int oldStart, int newStart, List<ParagraphStretch> result)
    {
        if (deleted.Count == 0 && inserted.Count == 0) return;
        var pairs = Pairs(deleted.Select(index => before[index]).ToList(), inserted.Select(index => after[index]).ToList());
        var d = 0;
        var i = 0;
        foreach (var (pairOld, pairNew) in pairs.Append((deleted.Count, inserted.Count)))
        {
            if (pairOld > d || pairNew > i)
                result.Add(new ParagraphStretch(oldStart + d, newStart + i, deleted[d..pairOld], inserted[i..pairNew], false, false));
            if (pairOld < deleted.Count)
                result.Add(new ParagraphStretch(oldStart + pairOld, newStart + pairNew, [deleted[pairOld]], [inserted[pairNew]], true, false));
            d = pairOld + 1;
            i = pairNew + 1;
        }
        deleted.Clear();
        inserted.Clear();
    }

    private List<(int Old, int New)> Pairs(IReadOnlyList<ParagraphBlock> old, IReadOnlyList<ParagraphBlock> fresh)
    {
        var oldWords = old.Select(paragraph => Words(paragraph.Text)).ToList();
        var newWords = fresh.Select(paragraph => Words(paragraph.Text)).ToList();
        var score = new double[old.Count + 1, fresh.Count + 1];
        for (var a = old.Count - 1; a >= 0; a--)
        {
            for (var b = fresh.Count - 1; b >= 0; b--)
            {
                var best = Math.Max(score[a + 1, b], score[a, b + 1]);
                var similarity = Similarity(oldWords[a], newWords[b]);
                if (similarity >= Threshold) best = Math.Max(best, score[a + 1, b + 1] + similarity);
                score[a, b] = best;
            }
        }
        var pairs = new List<(int, int)>();
        var x = 0;
        var y = 0;
        while (x < old.Count && y < fresh.Count)
        {
            var similarity = Similarity(oldWords[x], newWords[y]);
            if (similarity >= Threshold && score[x, y] == score[x + 1, y + 1] + similarity)
            {
                pairs.Add((x, y));
                x++;
                y++;
            }
            else if (score[x, y] == score[x + 1, y]) x++;
            else y++;
        }
        return pairs;
    }

    private Dictionary<string, int> Words(string text)
    {
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var word in tokens.Split(text).Where(token => !string.IsNullOrWhiteSpace(token)))
            counts[word] = counts.GetValueOrDefault(word) + 1;
        return counts;
    }

    private static double Similarity(Dictionary<string, int> left, Dictionary<string, int> right)
    {
        var total = left.Values.Sum() + right.Values.Sum();
        if (total == 0) return 1;
        var common = left.Sum(pair => Math.Min(pair.Value, right.GetValueOrDefault(pair.Key)));
        return 2.0 * common / total;
    }
}
