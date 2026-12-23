using PulseOffice.Foundation.Modules;

namespace PulseOffice.Scripting;

public sealed class DeferredScriptEngine(ScriptLanguage language, Func<IScriptEngine> create) : IScriptEngine
{
    private readonly Lazy<IScriptEngine> _engine = new(create ?? throw new ArgumentNullException(nameof(create)));

    public ScriptLanguage Language => language;

    public bool IsCreated => _engine.IsValueCreated;

    public string DisplayName => _engine.Value.DisplayName;

    public string RuntimeVersion => _engine.Value.RuntimeVersion;

    public bool IsSandboxed => _engine.Value.IsSandboxed;

    public IReadOnlySet<string> Keywords => _engine.Value.Keywords;

    public IReadOnlyList<ScriptDiagnostic> Analyze(string source) => _engine.Value.Analyze(source);

    public Task<ScriptResult> ExecuteAsync(string source, ScriptContext context, CancellationToken ct = default) =>
        _engine.Value.ExecuteAsync(source, context, ct);

    public IReadOnlyList<CompletionItem> Complete(string source, ScriptPosition position, ScriptApiCatalog api, ModuleKind module) =>
        _engine.Value.Complete(source, position, api, module);

    public ValueTask DisposeAsync() => _engine.IsValueCreated ? _engine.Value.DisposeAsync() : ValueTask.CompletedTask;
}
