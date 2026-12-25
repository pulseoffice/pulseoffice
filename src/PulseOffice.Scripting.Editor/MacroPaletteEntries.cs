using PulseOffice.Foundation.Text;
using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using PulseOffice.UI.Commands;

namespace PulseOffice.Scripting.Editor;

public interface IModuleMacroRunTarget
{
    ModuleKind Module { get; }

    MacroRunTarget? Current();
}

public interface IMacroPaletteEntries
{
    IReadOnlyList<CommandDefinition> Matching(string query, ModuleKind module);
}

public sealed class MacroPaletteEntries(IEnumerable<IModuleMacroRunTarget> targets, IDocumentMacroLauncher launcher, ITextCatalog texts) : IMacroPaletteEntries
{
    private readonly SearchFolding _folding = new();

    private const int Limit = 8;

    public IReadOnlyList<CommandDefinition> Matching(string query, ModuleKind module)
    {
        if (string.IsNullOrWhiteSpace(query)) return [];
        if (targets.FirstOrDefault(candidate => candidate.Module == module)?.Current() is not { } target) return [];
        var wanted = _folding.Query(query);
        return [.. target.Library.All
            .Where(macro => wanted.Finds(macro.Name))
            .Take(Limit)
            .Select(macro => new CommandDefinition
            {
                Id = new CommandId($"{Prefix(module)}.macro.run.{macro.Name}"),
                Module = module,
                IconKey = $"{Prefix(module)}.macro.run",
                TitleOverride = texts.Format("macro.palette.run", macro.Name),
                Keywords = [macro.Name, macro.Language.ToString()],
                Surface = CommandSurface.Palette,
                Execute = (_, ct) => launcher.RunAsync(target, macro.Name, ct),
            })];
    }

    private string Prefix(ModuleKind module) => module switch
    {
        ModuleKind.Sheets => "ledger",
        ModuleKind.Documents => "folio",
        _ => "deck",
    };
}
