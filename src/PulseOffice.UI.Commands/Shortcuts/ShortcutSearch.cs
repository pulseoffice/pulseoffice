using PulseOffice.Foundation.Text;
namespace PulseOffice.UI.Commands.Shortcuts;

public interface IShortcutSearch
{
    bool Matches(ShortcutEntry entry, string? gesture, string? query);

    bool Matches(string? gesture, GestureChord chord);
}

public sealed class ShortcutSearch(IGestureNotation notation) : IShortcutSearch
{
    private readonly SearchFolding _folding = new();

    private readonly GestureChordParser _parser = new();

    public bool Matches(ShortcutEntry entry, string? gesture, string? query)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (string.IsNullOrWhiteSpace(query)) return true;

        var shown = gesture is null ? string.Empty : notation.Display(gesture);

        if (shown.Length > 0 && shown.Equals(query.Trim(), StringComparison.CurrentCultureIgnoreCase)) return true;

        var haystack = string.Join(' ', [entry.Title, entry.Trail ?? string.Empty, entry.Id, .. entry.Keywords]);

        return query.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .All(term => _folding.Query(term).Finds(haystack)
                || ChordTextMatches(shown, term)
                || ChordTextMatches(gesture, term));
    }

    private static bool ChordTextMatches(string? chord, string term)
    {
        if (string.IsNullOrEmpty(chord)) return false;
        if (!term.Contains('+') || term.Length == 1) return chord.Contains(term, StringComparison.CurrentCultureIgnoreCase);

        var keys = chord.Split('+');
        var typed = term.Split('+');
        if (typed[^1].Length == 0) typed = typed[..^1];
        if (typed.Length == 0 || typed.Length > keys.Length) return false;

        for (var index = 0; index < typed.Length - 1; index++)
            if (!keys[index].Equals(typed[index], StringComparison.CurrentCultureIgnoreCase)) return false;

        var last = keys[typed.Length - 1];
        var partial = typed[^1];
        return last.Equals(partial, StringComparison.CurrentCultureIgnoreCase)
            || (partial.Length > 1 && last.StartsWith(partial, StringComparison.CurrentCultureIgnoreCase));
    }

    public bool Matches(string? gesture, GestureChord chord)
    {
        ArgumentNullException.ThrowIfNull(chord);
        return _parser.Parse(gesture) is { } parsed
            && string.Equals(parsed.Canonical(), chord.Canonical(), StringComparison.OrdinalIgnoreCase);
    }
}
