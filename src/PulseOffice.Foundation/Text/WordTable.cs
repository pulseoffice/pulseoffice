using System.Diagnostics.CodeAnalysis;

namespace PulseOffice.Foundation.Text;

public sealed class WordTable<TValue>
{
    private readonly Dictionary<string, TValue> _exact = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, TValue>? _alike;

    public WordTable(IEnumerable<KeyValuePair<string, TValue>> entries, IWordMatch match)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(match);
        foreach (var (word, value) in entries) _exact.TryAdd(word, value);
        if (match.IsCaseOnly) return;
        _alike = _exact.GroupBy(entry => entry.Key, match)
            .Where(words => words.Count() == 1)
            .ToDictionary(words => words.Key, words => words.First().Value, match);
    }

    public IReadOnlyCollection<string> Words => _exact.Keys;

    public bool Contains(string word) => _exact.ContainsKey(word);

    public bool TryGet(string word, [MaybeNullWhen(false)] out TValue value) => _exact.TryGetValue(word, out value) || TryGetAlike(word, out value);

    public bool TryGetExact(string word, [MaybeNullWhen(false)] out TValue value) => _exact.TryGetValue(word, out value);

    public bool TryGetAlike(string word, [MaybeNullWhen(false)] out TValue value)
    {
        value = default;
        return _alike is not null && _alike.TryGetValue(word, out value);
    }
}
