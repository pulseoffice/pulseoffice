namespace PulseOffice.Text.Spelling;

public interface ISpellingIgnores
{
    bool Ignores(string text, WordSpan word, string? scope);

    IReadOnlyList<WordSpan> Kept(string text, IReadOnlyList<WordSpan> words, string? scope);

    void IgnoreEverywhere(string word);

    void IgnoreOnce(string scope, string text, WordSpan word);

    event EventHandler? Changed;
}

public sealed class SpellingIgnores : ISpellingIgnores
{
    private readonly HashSet<string> _everywhere = new(StringComparer.Ordinal);
    private readonly HashSet<(string Scope, string Word, int Occurrence)> _once = [];

    public event EventHandler? Changed;

    public bool Ignores(string text, WordSpan word, string? scope)
    {
        ArgumentNullException.ThrowIfNull(text);
        return _everywhere.Contains(word.Text)
               || scope is not null && _once.Count > 0 && _once.Contains((scope, word.Text, Occurrence(text, word)));
    }

    public IReadOnlyList<WordSpan> Kept(string text, IReadOnlyList<WordSpan> words, string? scope)
    {
        ArgumentNullException.ThrowIfNull(words);
        if (_everywhere.Count == 0 && _once.Count == 0) return words;
        return [.. words.Where(word => !Ignores(text, word, scope))];
    }

    public void IgnoreEverywhere(string word)
    {
        ArgumentException.ThrowIfNullOrEmpty(word);
        if (_everywhere.Add(word)) Changed?.Invoke(this, EventArgs.Empty);
    }

    public void IgnoreOnce(string scope, string text, WordSpan word)
    {
        ArgumentException.ThrowIfNullOrEmpty(scope);
        ArgumentNullException.ThrowIfNull(text);
        ArgumentException.ThrowIfNullOrEmpty(word.Text);
        if (_once.Add((scope, word.Text, Occurrence(text, word)))) Changed?.Invoke(this, EventArgs.Empty);
    }

    private static int Occurrence(string text, WordSpan word)
    {
        var count = 0;
        var limit = Math.Min(word.Start, text.Length);
        for (var at = text.IndexOf(word.Text, StringComparison.Ordinal); at >= 0 && at < limit; at = text.IndexOf(word.Text, at + 1, StringComparison.Ordinal))
            if (Bounded(text, at, word.Text.Length)) count++;
        return count;
    }

    private static bool Bounded(string text, int start, int length) =>
        (start == 0 || !char.IsLetterOrDigit(text[start - 1])) && (start + length >= text.Length || !char.IsLetterOrDigit(text[start + length]));
}
