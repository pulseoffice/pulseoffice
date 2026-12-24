using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Document.Forms;
using PulseOffice.Foundation.Modules;
using PulseOffice.Scripting;
using PulseOffice.Scripting.Editor;
using PulseOffice.Security;
using PulseOffice.UI.Controls.Macros;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class Round402BoundPythonMacroTests
{
    private sealed class Allowing : IDocumentMacroGate
    {
        public Task<bool> AllowAsync(IMacroSignatureHolder document, string macroName, PulseOffice.UI.Controls.Macros.MacroRunOrigin origin, CancellationToken ct = default) => Task.FromResult(true);
    }

    private sealed class Unchanged : IMacroPermissionPolicy
    {
        public ScriptPermissions For(ScriptLanguage language, string source, ScriptPermissions baseline) => baseline;
    }

    private sealed class Recording : IScriptEngine
    {
        public ScriptPermissions? Seen { get; private set; }

        public ScriptLanguage Language => ScriptLanguage.Python;

        public string DisplayName => "Python";

        public string RuntimeVersion => "test";

        public bool IsSandboxed => false;

        public IReadOnlyList<ScriptDiagnostic> Analyze(string source) => [];

        public Task<ScriptResult> ExecuteAsync(string source, ScriptContext context, CancellationToken ct = default)
        {
            Seen = context.Permissions;
            return Task.FromResult(new ScriptResult(true, null, [], TimeSpan.Zero));
        }

        public IReadOnlyList<CompletionItem> Complete(string source, ScriptPosition position, ScriptApiCatalog api, ModuleKind module) => [];

        public IReadOnlySet<string> Keywords { get; } = new HashSet<string>();

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    [Fact]
    public async Task A_python_macro_bound_to_an_event_runs_after_consent_like_from_the_editor()
    {
        var workbook = Workbook.CreateDefault();
        workbook.Macros.Store(new DocumentMacro("Scrivi", MacroLanguage.Python, "x = 1"));
        var engine = new Recording();
        var runner = new DocumentMacroRunner([engine], new Allowing(), new ScriptExecutionPermissions(), new Unchanged(), NullLogger<DocumentMacroRunner>.Instance);

        var result = await runner.RunAsync(new DocumentMacroCall(workbook, workbook.Macros, "Scrivi", ModuleKind.Sheets, new Dictionary<string, object>()), TestContext.Current.CancellationToken);

        Assert.True(result?.Succeeded);
        Assert.True(engine.Seen?.AllowsUnsandboxedEngines);
    }
}
