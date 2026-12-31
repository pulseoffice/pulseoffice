namespace PulseOffice.UI.Commands.Shortcuts;

public interface IShortcutTargetSource
{
    CommandDefinition? Create(CommandId id);

    IReadOnlyList<CommandDefinition> Available();
}
