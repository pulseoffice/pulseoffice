using PulseOffice.Foundation.Modules;
using PulseOffice.Scripting.Editor;

namespace PulseOffice.Presentations.UI;

public interface IDeckShowMacros
{
    Task RunAsync(Presentation deck, string reference, CancellationToken ct = default);
}

public sealed class DeckShowMacros(PulseOffice.Scripting.IModuleScriptGlobals globals, IDocumentMacroRunner runner) : IDeckShowMacros
{
    public Task RunAsync(Presentation deck, string reference, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(deck);
        ArgumentException.ThrowIfNullOrEmpty(reference);

        var name = deck.Macros.Find(reference) is not null ? reference : reference[(reference.LastIndexOfAny(['.', '/', ':']) + 1)..];
        var bound = new Dictionary<string, object>(globals.Globals) { ["event"] = "Interaction" };
        return runner.RunAsync(new DocumentMacroCall(deck, deck.Macros, name, ModuleKind.Presentations, bound), ct);
    }
}
