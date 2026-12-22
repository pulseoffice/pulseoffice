using PulseOffice.Foundation.Modules;

namespace PulseOffice.UI.Commands.Shortcuts;

public sealed class ShortcutScope
{
    public bool ActiveTogether(ModuleKind first, ModuleKind second) =>
        first == ModuleKind.Shell || second == ModuleKind.Shell || first == second;

    public bool Shadows(ModuleKind owner, ModuleKind other) =>
        owner != ModuleKind.Shell && other == ModuleKind.Shell;

    public bool Blocks(ModuleKind owner, ModuleKind other) =>
        ActiveTogether(owner, other) && !Shadows(owner, other);

    public bool Coexist(ModuleKind first, ModuleKind second) =>
        !ActiveTogether(first, second) || Shadows(first, second) || Shadows(second, first);

    public bool ActiveTogether(CommandDefinition first, CommandDefinition second)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        return ActiveTogether(first.Module, second.Module);
    }
}
