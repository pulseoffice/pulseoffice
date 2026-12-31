using PulseOffice.Foundation.Text;
using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using PulseOffice.UI.Commands;

namespace PulseOffice.Scripting.Editor;

public interface IModuleMacroRunTarget
{
    ModuleKind Module { get; }

    PulseOffice.Document.Forms.IMacroLibrary? Library { get; }

    MacroRunTarget? Current();
}

public interface IMacroPaletteEntries
{
    IReadOnlyList<CommandDefinition> Matching(string query, ModuleKind module);
}

public sealed class MacroPaletteEntries(IEnumerable<IModuleMacroRunTarget> targets, IDocumentMacroLauncher launcher, ITextCatalog texts, IMacroCommandIds ids, IMacroShortcuts shortcuts) : IMacroPaletteEntries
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
                Id = ids.Of(module, macro.Name),
                Module = module,
                IconKey = ids.RunCommand(module).Value,
                DefaultGesture = shortcuts.GestureOf(module, macro.Name),
                TitleOverride = texts.Format("macro.palette.run", macro.Name),
                Keywords = [macro.Name, macro.Language.ToString()],
                Surface = CommandSurface.Palette,
                Execute = (_, ct) => launcher.RunAsync(target, macro.Name, ct),
            })];
    }
}
