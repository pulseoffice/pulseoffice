using PulseOffice.Document.Commands;
using PulseOffice.Foundation.Modules;
using PulseOffice.Scripting;
using Xunit;

namespace PulseOffice.Tests.Shared;

public sealed record MacroSource(string JavaScript, string Python)
{
    public MacroSource(string shared)
        : this(shared, shared.Replace("true", "True", StringComparison.Ordinal).Replace("false", "False", StringComparison.Ordinal))
    {
    }

    public string For(string language) => language == MacroSmoke.JavaScript ? JavaScript : Python;
}

public sealed class MacroSmoke(ModuleKind module, IReadOnlyDictionary<string, object> globals, UndoStack history, Action? pump = null)
{
    public const string JavaScript = "javascript";

    public const string Python = "python";

    public static TheoryData<string> Languages() => new(JavaScript, Python);

    public IScriptExecutionPermissions Permissions { get; init; } = new ScriptExecutionPermissions();

    public bool ReadsFiles { get; init; }

    public List<string> Output { get; } = [];

    public void Run(string language, MacroSource source)
    {
        history.Clear();
        var permissions = ScriptPermissions.Sandboxed with { AllowsUnsandboxedEngines = true, MacroFolderWrite = true, FileSystemRead = ReadsFiles };
        ScriptResult result;
        using (Permissions.Enter(permissions))
        using (history.BeginTransaction("macro"))
        {
            var running = Engine(language).ExecuteAsync(source.For(language), new ScriptContext
            {
                Module = module,
                Globals = globals,
                Permissions = permissions,
                OnOutput = Output.Add,
            }, TestContext.Current.CancellationToken);
            if (pump is not null)
                while (!running.IsCompleted) pump();
            result = running.GetAwaiter().GetResult();
        }

        Assert.True(result.Succeeded, $"{language}: " + string.Join("; ", result.Diagnostics.Select(diagnostic => diagnostic.Message)));
    }

    public void UndoInOneStep()
    {
        Assert.True(history.CanUndo, "The macro left no undo step.");
        history.Undo();
        Assert.False(history.CanUndo, "The macro left more than one undo step.");
    }

    public void LeavesNoUndoStep() => Assert.False(history.CanUndo, "The macro left an undo step.");

    private static IScriptEngine Engine(string language) => language == JavaScript
        ? new PulseOffice.Scripting.JavaScript.JavaScriptEngine()
        : new PulseOffice.Scripting.Python.IronPythonScriptEngine();
}
