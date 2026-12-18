using PulseOffice.Document.Forms;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Foundation.Modules;
using PulseOffice.Scripting.Editor;

namespace PulseOffice.Sheets.UI;

public interface IFormEventRunner
{
    Task<bool> RaiseAsync(
        FormControlProperties control, FormControlEvent raised, CancellationToken ct = default);
}

public sealed class FormEventRunner(
    Scripting.IScriptGlobals globals,
    IActiveSheetContext context,
    IDocumentMacroRunner runner,
    IBoundMacroNotices notices) : IFormEventRunner
{
    public async Task<bool> RaiseAsync(
        FormControlProperties control, FormControlEvent raised, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(control);

        if (control.MacroFor(raised) is not { } name) return true;
        if (context.Workbook is not { } workbook) return true;
        if (workbook.Macros.Find(name) is null) notices.Missing(name);

        var result = await runner.RunAsync(
            new DocumentMacroCall(workbook, workbook.Macros, name, ModuleKind.Sheets, new Dictionary<string, object>
            {
                ["sheet"] = globals.Sheet,
                ["files"] = globals.Globals["files"],
                ["control"] = control.Name,
                ["event"] = raised.ToString(),
            }),
            ct).ConfigureAwait(true);
        notices.Report(name, result);

        if (raised != FormControlEvent.Approve) return true;
        return result is { Succeeded: true, Value: not false } || (result is null && workbook.Macros.Find(name) is null);
    }
}

public interface ISheetEventRunner
{
    Task RaiseAsync(Workbook workbook, Worksheet sheet, SheetEventKind kind, CellAddress? cell, CancellationToken ct = default);
}

public sealed class SheetEventRunner(
    Scripting.IScriptGlobals globals,
    IDocumentMacroRunner runner,
    IBoundMacroNotices notices) : ISheetEventRunner
{
    public async Task RaiseAsync(Workbook workbook, Worksheet sheet, SheetEventKind kind, CellAddress? cell, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        ArgumentNullException.ThrowIfNull(sheet);

        if (sheet.Events.For(kind) is not { } name) return;

        var bound = new Dictionary<string, object>
        {
            ["sheet"] = globals.Sheet,
            ["files"] = globals.Globals["files"],
            ["event"] = kind.ToString(),
            ["sheetName"] = sheet.Name,
        };
        if (cell is { } address) bound["cell"] = address.ToString();

        if (workbook.Macros.Find(name) is null)
        {
            notices.Missing(name);
            return;
        }
        var result = await runner.RunAsync(new DocumentMacroCall(workbook, workbook.Macros, name, ModuleKind.Sheets, bound), ct)
            .ConfigureAwait(true);
        notices.Report(name, result);
    }
}
