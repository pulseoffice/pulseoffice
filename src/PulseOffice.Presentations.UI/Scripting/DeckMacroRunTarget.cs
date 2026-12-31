using PulseOffice.Foundation.Modules;
using PulseOffice.Scripting.Editor;

namespace PulseOffice.Presentations.UI.Scripting;

public sealed class DeckMacroRunTarget(IActiveDeckContext context, DeckScriptGlobals globals) : IModuleMacroRunTarget
{
    public ModuleKind Module => ModuleKind.Presentations;

    public PulseOffice.Document.Forms.IMacroLibrary? Library => context.Target?.Deck.Macros;

    public MacroRunTarget? Current() =>
        context.Target is { } target ? new MacroRunTarget(ModuleKind.Presentations, target.Deck, target.Deck.Macros, globals.Globals) : null;
}
