using PulseOffice.Scripting.Editor.Facades;
namespace PulseOffice.Sheets.UI.Scripting;

public interface IScriptGlobals : PulseOffice.Scripting.IModuleScriptGlobals
{
    SheetFacade Sheet { get; }
}

public sealed class ScriptGlobals(
    IScriptDispatcher dispatcher,
    PulseOffice.Scripting.IScriptOutput output,
    PulseOffice.UI.Controls.Services.IStatusBarService status,
    LedgerScriptHost host,
    IScriptCommands commands,
    PulseOffice.Scripting.IScriptValueText values,
    DocumentFacade document,
    SheetFacade sheet,
    PivotFacade pivot,
    SlicerFacade slicers,
    PrintFacade print,
    FormatRuleFacade rules,
    ValidationFacade validation,
    FilterFacade filter,
    ScenarioFacade scenarios,
    SolverFacade solver,
    BookFacade book,
    CellsFacade cells,
    ObjectsFacade objects,
    CommentsFacade comments,
    PulseOffice.Scripting.ScriptFilesFacade files) : IScriptGlobals
{
    public PulseOffice.Foundation.Modules.ModuleKind Module => PulseOffice.Foundation.Modules.ModuleKind.Sheets;

    public SheetFacade Sheet { get; } = sheet;

    public IReadOnlyDictionary<string, object> Globals { get; } = new Dictionary<string, object>
    {
        ["app"] = new AppFacade(dispatcher, output, status, host, commands, PulseOffice.Foundation.Modules.ModuleKind.Sheets, values),
        ["doc"] = document,
        ["sheet"] = sheet,
        ["pivot"] = pivot,
        ["slicers"] = slicers,
        ["page"] = print,
        ["rules"] = rules,
        ["validation"] = validation,
        ["filter"] = filter,
        ["scenarios"] = scenarios,
        ["solver"] = solver,
        ["book"] = book,
        ["cells"] = cells,
        ["objects"] = objects,
        ["comments"] = comments,
        ["files"] = files,
    };
}
