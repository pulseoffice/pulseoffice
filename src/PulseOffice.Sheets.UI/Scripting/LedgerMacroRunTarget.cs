using PulseOffice.Foundation.Modules;
using PulseOffice.Scripting.Editor;

namespace PulseOffice.Sheets.UI.Scripting;

public sealed class LedgerMacroRunTarget(IActiveSheetContext context, IScriptGlobals facades) : IModuleMacroRunTarget
{
    public ModuleKind Module => ModuleKind.Sheets;

    public PulseOffice.Document.Forms.IMacroLibrary? Library => context.Workbook?.Macros;

    public MacroRunTarget? Current() =>
        context.Workbook is { } workbook ? new MacroRunTarget(ModuleKind.Sheets, workbook, workbook.Macros, facades.Globals) : null;
}
