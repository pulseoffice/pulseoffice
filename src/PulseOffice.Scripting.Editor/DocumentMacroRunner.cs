using Microsoft.Extensions.Logging;
using PulseOffice.Document.Forms;
using PulseOffice.Foundation.Modules;
using PulseOffice.Security;

namespace PulseOffice.Scripting.Editor;

public sealed record DocumentMacroCall(
    IMacroSignatureHolder Holder,
    IMacroLibrary Library,
    string Name,
    ModuleKind Module,
    IReadOnlyDictionary<string, object> Globals,
    PulseOffice.UI.Controls.Macros.MacroRunOrigin Origin = PulseOffice.UI.Controls.Macros.MacroRunOrigin.Document);

public interface IDocumentMacroRunner
{
    Task<ScriptResult?> RunAsync(DocumentMacroCall call, CancellationToken ct = default);
}

public sealed class DocumentMacroRunner(
    IEnumerable<IScriptEngine> engines,
    PulseOffice.UI.Controls.Macros.IDocumentMacroGate gate,
    IScriptExecutionPermissions permissions,
    IMacroPermissionPolicy policy,
    ILogger<DocumentMacroRunner> logger) : IDocumentMacroRunner
{
    public async Task<ScriptResult?> RunAsync(DocumentMacroCall call, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(call);

        if (call.Library.Find(call.Name) is not { } macro)
        {
            logger.LogWarning("A bound event refers to a missing macro: {Macro}", call.Name);
            return null;
        }

        if (!await gate.AllowAsync(call.Holder, macro.Name, call.Origin, ct).ConfigureAwait(true)) return null;

        var language = macro.Language == MacroLanguage.Python ? ScriptLanguage.Python : ScriptLanguage.JavaScript;
        if (engines.FirstOrDefault(candidate => candidate.Language == language) is not { } engine)
        {
            logger.LogWarning("No engine for {Language}, macro {Macro} was not run", language, macro.Name);
            return null;
        }

        var allowed = policy.For(language, macro.Source, ScriptPermissions.Sandboxed with { AllowsUnsandboxedEngines = true });
        using var scope = permissions.Enter(allowed);
        var result = await engine.ExecuteAsync(
            macro.Source,
            new ScriptContext { Module = call.Module, Globals = call.Globals, Permissions = allowed },
            ct).ConfigureAwait(true);

        if (!result.Succeeded)
            logger.LogWarning(
                "Macro {Macro} failed: {Error}",
                macro.Name,
                string.Join("; ", result.Diagnostics.Select(diagnostic => diagnostic.Message)));

        return result;
    }
}
