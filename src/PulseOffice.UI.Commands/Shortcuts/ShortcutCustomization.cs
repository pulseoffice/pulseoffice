namespace PulseOffice.UI.Commands.Shortcuts;

public interface IShortcutBindingStore
{
    IReadOnlyDictionary<string, string?> Load();

    void Save(IReadOnlyDictionary<string, string?> overrides);
}

public interface IShortcutCustomization
{
    int ApplySaved();

    IReadOnlyList<string> Apply(IReadOnlyDictionary<string, string?> edits);
}

public sealed class ShortcutCustomization(
    CommandRegistry registry, IShortcutBindingStore store, IEnumerable<IShortcutTargetSource>? sources = null) : IShortcutCustomization
{
    private readonly GestureChordParser _parser = new();

    public int ApplySaved()
    {
        var applied = 0;

        foreach (var (id, gesture) in store.Load())
        {
            if (gesture is not null && _parser.Parse(gesture) is null) continue;
            if (Bind(id, gesture)) applied++;
        }

        if (applied > 0) registry.NotifyBindingsChanged();
        return applied;
    }

    public IReadOnlyList<string> Apply(IReadOnlyDictionary<string, string?> edits)
    {
        ArgumentNullException.ThrowIfNull(edits);

        var refused = new List<string>();
        foreach (var (id, gesture) in edits)
            if ((gesture is not null && _parser.Parse(gesture) is null) || !Bind(id, gesture))
                refused.Add(id);

        var overrides = new Dictionary<string, string?>(store.Load(), StringComparer.Ordinal);

        foreach (var id in edits.Keys.Except(refused, StringComparer.Ordinal))
        {
            var command = registry.Find(new CommandId(id));
            if (command is null) continue;

            if (Same(command.DefaultGesture, registry.FactoryGestureOf(command.Id))) overrides.Remove(id);
            else overrides[id] = command.DefaultGesture;
            if (command is { IsDocumentMacro: true, DefaultGesture: null }) registry.Unregister(command.Id);
        }

        store.Save(overrides);
        registry.NotifyBindingsChanged();
        return refused;
    }

    private bool Bind(string id, string? gesture)
    {
        var command = new CommandId(id);
        if (registry.Find(command) is null && sources?.Select(source => source.Create(command)).FirstOrDefault(created => created is not null) is { } target)
            registry.Register(target);
        return registry.Rebind(command, gesture);
    }

    private bool Same(string? first, string? second) =>
        string.Equals(_parser.Parse(first)?.Canonical(), _parser.Parse(second)?.Canonical(), StringComparison.OrdinalIgnoreCase);
}
