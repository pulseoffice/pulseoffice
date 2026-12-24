using PulseOffice.Foundation.Modules;
using PulseOffice.Scripting.Editor;

namespace PulseOffice.Documents.UI.Scripting;

public sealed class FolioMacroRunTarget(IActiveFolioContext context, FolioMacroEventsSource source) : IModuleMacroRunTarget
{
    public ModuleKind Module => ModuleKind.Documents;

    public MacroRunTarget? Current() =>
        context.Target?.Editor is { } editor && source.Request() is { } request
            ? new MacroRunTarget(ModuleKind.Documents, editor.Document, editor.Document.Macros, request.Globals)
            : null;
}
