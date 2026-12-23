namespace PulseOffice.Scripting;

public enum ScriptCapability
{
    FileSystemRead,
    FileSystemWrite,
    MacroFolderWrite,
    Network,
    LaunchProcesses,
    DatabaseAccess,
}

public sealed class ScriptPermissionException(ScriptCapability capability)
    : UnauthorizedAccessException($"The macro is not allowed this operation ({capability}): macros run in a sandbox."), IScriptRefusal
{
    public ScriptMessage Refusal { get; } = new($"The macro is not allowed this operation ({capability}): macros run in a sandbox.", ScriptRefusals.SandboxKey);

    public ScriptCapability Capability { get; } = capability;
}

public interface IScriptExecutionPermissions
{
    ScriptPermissions Current { get; }

    ScriptLanguage? Language { get; }

    CancellationToken Cancellation { get; }

    IDisposable Enter(ScriptPermissions permissions);

    IDisposable Enter(ScriptPermissions permissions, CancellationToken cancellation);

    IDisposable Enter(ScriptPermissions permissions, CancellationToken cancellation, ScriptLanguage language);

    void Demand(ScriptCapability capability);
}

public sealed class ScriptExecutionPermissions : IScriptExecutionPermissions
{
    private readonly AsyncLocal<RunScope?> _current = new();

    public ScriptPermissions Current => _current.Value?.Permissions ?? ScriptPermissions.Sandboxed;

    public CancellationToken Cancellation => _current.Value?.Cancellation ?? CancellationToken.None;

    public ScriptLanguage? Language => _current.Value?.Language;

    public IDisposable Enter(ScriptPermissions permissions) => Enter(permissions, Cancellation);

    public IDisposable Enter(ScriptPermissions permissions, CancellationToken cancellation) =>
        Enter(permissions, cancellation, _current.Value?.Language);

    public IDisposable Enter(ScriptPermissions permissions, CancellationToken cancellation, ScriptLanguage language) =>
        Enter(permissions, cancellation, (ScriptLanguage?)language);

    private IDisposable Enter(ScriptPermissions permissions, CancellationToken cancellation, ScriptLanguage? language)
    {
        ArgumentNullException.ThrowIfNull(permissions);
        var previous = _current.Value;
        _current.Value = new RunScope(permissions, cancellation, language);
        return new Scope(this, previous);
    }

    public void Demand(ScriptCapability capability)
    {
        var current = Current;
        var allowed = capability switch
        {
            ScriptCapability.FileSystemRead => current.FileSystemRead,
            ScriptCapability.FileSystemWrite => current.FileSystemWrite,
            ScriptCapability.MacroFolderWrite => current.MacroFolderWrite || current.FileSystemWrite,
            ScriptCapability.Network => current.Network,
            ScriptCapability.LaunchProcesses => current.LaunchProcesses,
            ScriptCapability.DatabaseAccess => current.DatabaseAccess,
            _ => false,
        };
        if (!allowed) throw new ScriptPermissionException(capability);
    }

    private sealed record RunScope(ScriptPermissions Permissions, CancellationToken Cancellation, ScriptLanguage? Language);

    private sealed class Scope(ScriptExecutionPermissions owner, RunScope? previous) : IDisposable
    {
        private bool _disposed;

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            owner._current.Value = previous;
        }
    }
}
