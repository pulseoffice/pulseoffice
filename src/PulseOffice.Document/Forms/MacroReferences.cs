namespace PulseOffice.Document.Forms;

public interface IMacroReferences
{
    Action? Rename(string from, string to);
}

public sealed class NoMacroReferences : IMacroReferences
{
    public Action? Rename(string from, string to) => null;
}

public sealed class MacroReferenceUndo
{
    private readonly List<Action> _undo = [];

    public void Add(Action undo) => _undo.Add(undo);

    public Action? Build()
    {
        if (_undo.Count == 0) return null;
        var steps = _undo.ToArray();
        return () =>
        {
            for (var i = steps.Length - 1; i >= 0; i--) steps[i]();
        };
    }
}

public static class MacroReferenceNames
{
    public static bool Refers(string? reference, string name)
    {
        if (string.IsNullOrWhiteSpace(reference)) return false;
        var trimmed = reference.Trim();
        if (string.Equals(trimmed, name, StringComparison.OrdinalIgnoreCase)) return true;
        var tail = trimmed[(trimmed.LastIndexOfAny(['.', '/', ':']) + 1)..];
        return tail.Length < trimmed.Length && string.Equals(tail, name, StringComparison.OrdinalIgnoreCase);
    }

    public static FormControlProperties? Renamed(FormControlProperties properties, string from, string to)
    {
        ArgumentNullException.ThrowIfNull(properties);
        var events = properties.Events.Where(pair => Refers(pair.Value, from)).Select(pair => pair.Key).ToList();
        if (events.Count == 0) return null;
        var renamed = properties;
        foreach (var raised in events) renamed = renamed.Bind(raised, to);
        return renamed;
    }
}
