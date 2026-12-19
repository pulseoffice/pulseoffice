namespace PulseOffice.Text.Spelling;

public interface ISpellingIgnores
{
    bool Ignores(string word, string? scope);

    void IgnoreEverywhere(string word);

    void IgnoreIn(string scope, string word);

    event EventHandler? Changed;
}

public sealed class SpellingIgnores : ISpellingIgnores
{
    private readonly HashSet<string> _everywhere = new(StringComparer.Ordinal);
    private readonly HashSet<(string Scope, string Word)> _scoped = [];

    public event EventHandler? Changed;

    public bool Ignores(string word, string? scope) =>
        _everywhere.Contains(word) || scope is not null && _scoped.Contains((scope, word));

    public void IgnoreEverywhere(string word)
    {
        ArgumentException.ThrowIfNullOrEmpty(word);
        if (_everywhere.Add(word)) Changed?.Invoke(this, EventArgs.Empty);
    }

    public void IgnoreIn(string scope, string word)
    {
        ArgumentException.ThrowIfNullOrEmpty(scope);
        ArgumentException.ThrowIfNullOrEmpty(word);
        if (_scoped.Add((scope, word))) Changed?.Invoke(this, EventArgs.Empty);
    }
}
