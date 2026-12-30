using System.Collections;
using System.Collections.Frozen;
using System.IO.Compression;
using System.Resources;
using System.Runtime.CompilerServices;

namespace PulseOffice.Foundation.Text;

public interface IUnspacedWords
{
    bool StartsAt(string text, int index);
}

public sealed class UnspacedWords(ISyllableClusters clusters) : IUnspacedWords
{
    private const int UnknownCost = 100;

    private static readonly FrozenDictionary<UnspacedScript, Lazy<WordList>> Lists =
        new[] { UnspacedScript.Thai, UnspacedScript.Lao, UnspacedScript.Khmer, UnspacedScript.Burmese }
            .ToFrozenDictionary(script => script, script => new Lazy<WordList>(() => Load(script)));

    private readonly ConditionalWeakTable<string, BitArray> _starts = [];

    public UnspacedWords() : this(new SyllableClusters())
    {
    }

    public bool StartsAt(string text, int index)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (index <= 0 || index >= text.Length) return false;
        var (before, after) = (clusters.ScriptOf(text[index - 1]), clusters.ScriptOf(text[index]));
        if (before == UnspacedScript.None && after == UnspacedScript.None) return false;
        if (clusters.Splits(text, index)) return false;
        if (before != after) return char.IsLetter(text[index]) && (char.IsLetter(text[index - 1]) || before != UnspacedScript.None && !char.IsDigit(text[index - 1]));
        return _starts.GetValue(text, Starts)[index];
    }

    private BitArray Starts(string text)
    {
        var starts = new BitArray(text.Length);
        for (var start = 0; start < text.Length;)
        {
            var script = clusters.ScriptOf(text[start]);
            var end = start + 1;
            while (end < text.Length && clusters.ScriptOf(text[end]) == script) end++;
            if (script != UnspacedScript.None) Mark(text, start, end, Lists[script].Value, starts);
            start = end;
        }
        return starts;
    }

    private void Mark(string text, int start, int end, WordList words, BitArray starts)
    {
        var length = end - start;
        var cost = new int[length + 1];
        var next = new int[length + 1];
        var known = new bool[length + 1];
        var lookup = words.Words.GetAlternateLookup<ReadOnlySpan<char>>();
        for (var from = length - 1; from >= 0; from--)
        {
            var step = 1;
            while (from + step < length && clusters.Splits(text, start + from + step)) step++;
            (next[from], cost[from]) = (from + step, cost[from + step] + UnknownCost * step);
            for (var size = 2; size <= Math.Min(words.Longest, length - from); size++)
            {
                if (cost[from + size] + 1 >= cost[from]) continue;
                if (!lookup.Contains(text.AsSpan(start + from, size)) || clusters.Splits(text, start + from + size)) continue;
                (next[from], cost[from], known[from]) = (from + size, cost[from + size] + 1, true);
            }
        }
        for (var at = 0; next[at] < length; at = next[at])
            if (known[at] || known[next[at]]) starts[start + next[at]] = true;
    }

    private static WordList Load(UnspacedScript script)
    {
        var name = $"PulseOffice.Foundation.WordBreaks.{script.ToString().ToLowerInvariant()}.txt.gz";
        using var stream = typeof(UnspacedWords).Assembly.GetManifestResourceStream(name)
            ?? throw new MissingManifestResourceException($"Missing resource {name}.");
        using var reader = new StreamReader(new GZipStream(stream, CompressionMode.Decompress));
        var words = new HashSet<string>(StringComparer.Ordinal);
        while (reader.ReadLine() is { } word) words.Add(word);
        return new WordList(words, words.Max(word => word.Length));
    }

    private sealed record WordList(HashSet<string> Words, int Longest);
}
