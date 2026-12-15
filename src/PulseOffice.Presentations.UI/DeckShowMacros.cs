using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using PulseOffice.Scripting;
using PulseOffice.Scripting.Editor;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Presentations.UI;

public interface IDeckShowMacros
{
    Task RunAsync(Presentation deck, string reference, CancellationToken ct = default);
}

public sealed class DeckShowMacros(PulseOffice.Scripting.IModuleScriptGlobals globals, IDocumentMacroRunner runner, IStatusBarService status, ITextCatalog texts) : IDeckShowMacros
{
    public async Task RunAsync(Presentation deck, string reference, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(deck);
        ArgumentException.ThrowIfNullOrEmpty(reference);

        var name = deck.Macros.Find(reference) is not null ? reference : reference[(reference.LastIndexOfAny(['.', '/', ':']) + 1)..];
        if (deck.Macros.Find(name) is null)
        {
            status.Report(texts.Format("deck.show.macroMissing", name), NotificationSeverity.Warning);
            return;
        }

        var bound = new Dictionary<string, object>(globals.Globals) { ["event"] = "Interaction" };
        var result = await runner.RunAsync(new DocumentMacroCall(deck, deck.Macros, name, ModuleKind.Presentations, bound), ct).ConfigureAwait(true);
        if (result is not { Succeeded: false }) return;

        var reason = result.Diagnostics.Count > 0 ? result.Diagnostics[0].Describe(key => texts[key]) : string.Empty;
        status.Report(texts.Format("deck.show.macroFailed", name, reason), NotificationSeverity.Warning);
    }
}
