using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using PulseOffice.Scripting;
using PulseOffice.Sheets.UI.Scripting;
using PulseOffice.Scripting.Editor;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Values;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Sheets.UI;

public sealed class LedgerMacroCommands(
    IActiveSheetContext context,
    IScriptApiProvider api,
    IScriptGlobals facades,
    IMacroEditorLauncher editor,
    IDocumentMacroLauncher launcher) : LedgerCommandSet(context)
{
    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        Macro("ledger.macro.editor") with { DefaultGesture = "Alt+F11" },
        Macro("ledger.macro.run") with
        {
            DefaultGesture = "Alt+F8",
            Execute = (_, ct) => Context.Workbook is { } workbook
                ? launcher.ChooseAndRunAsync(new MacroRunTarget(ModuleKind.Sheets, workbook, workbook.Macros, facades.Globals), ct)
                : Task.CompletedTask,
        },
    ];

    private CommandDefinition Macro(string id) =>
        Prototype(id) with
        {
            MenuPath = "tools/macros",
            Surface = CommandSurface.Advanced,
            RequiredState = DocumentState.DocumentOpen,
            EnabledWhen = _ => Context.HasTarget,
            Execute = (_, ct) => editor.ShowAsync(
                new MacroEditorRequest(ModuleKind.Sheets, facades.Globals, api.Catalog,
                    Context.Workbook?.Macros, "command.ledger.macro.editor.title", Context.History,
                    References: Context.Workbook is { } workbook ? new WorkbookMacroReferences(workbook) : null),
                ct),
        };
}
