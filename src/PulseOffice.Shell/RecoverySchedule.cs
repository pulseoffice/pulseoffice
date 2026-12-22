namespace PulseOffice.Shell;

public interface IRecoverySchedule
{
    void Changed(object document, DateTimeOffset now);

    bool Due(object document, DateTimeOffset now, TimeSpan period);

    void Written(object document, DateTimeOffset now);

    void Forget(object document);

    bool Tracks(object document);
}

public sealed class RecoverySchedule : IRecoverySchedule
{
    public static readonly TimeSpan FirstDelay = TimeSpan.FromSeconds(5);

    private readonly Dictionary<object, State> _states = new(ReferenceEqualityComparer.Instance);

    public void Changed(object document, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(document);
        var state = _states.TryGetValue(document, out var known) ? known : new State();
        state.Pending = true;
        state.FirstChange ??= now;
        _states[document] = state;
    }

    public bool Due(object document, DateTimeOffset now, TimeSpan period) =>
        _states.TryGetValue(document, out var state) && state.Pending && (state.LastWritten is { } written
            ? now - written >= period
            : now - (state.FirstChange ?? now) >= FirstDelay);

    public void Written(object document, DateTimeOffset now)
    {
        if (!_states.TryGetValue(document, out var state)) return;
        state.Pending = false;
        state.LastWritten = now;
    }

    public void Forget(object document) => _states.Remove(document);

    public bool Tracks(object document) => _states.ContainsKey(document);

    private sealed class State
    {
        public bool Pending { get; set; }

        public DateTimeOffset? FirstChange { get; set; }

        public DateTimeOffset? LastWritten { get; set; }
    }
}
