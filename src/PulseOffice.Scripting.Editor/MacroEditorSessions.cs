namespace PulseOffice.Scripting.Editor;

public interface IMacroEditorSessions
{
    int Open { get; }

    IDisposable Enter();
}

public sealed class MacroEditorSessions : IMacroEditorSessions
{
    public int Open { get; private set; }

    public IDisposable Enter()
    {
        Open++;
        return new Session(this);
    }

    private sealed class Session(MacroEditorSessions owner) : IDisposable
    {
        private bool _closed;

        public void Dispose()
        {
            if (_closed) return;
            _closed = true;
            owner.Open--;
        }
    }
}
