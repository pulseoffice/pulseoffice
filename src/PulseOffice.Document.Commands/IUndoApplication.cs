namespace PulseOffice.Document.Commands;

public interface IUndoApplication
{
    void Apply(Action change);
}

public sealed class ImmediateUndoApplication : IUndoApplication
{
    public static ImmediateUndoApplication Instance { get; } = new();

    public void Apply(Action change) => change();
}
