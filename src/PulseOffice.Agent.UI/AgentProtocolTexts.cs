using PulseOffice.Localization;
using PulseOffice.UI.Commands;

namespace PulseOffice.Agent.UI;

public interface IAgentProtocolTexts
{
    ITextCatalog Catalog { get; }

    string TitleOf(CommandDefinition command);

    string? DescriptionOf(CommandDefinition command);

    string? CategoryOf(CommandDefinition command);
}

public sealed class AgentProtocolTexts(ITextCatalog english) : IAgentProtocolTexts
{
    public ITextCatalog Catalog => english;

    public string TitleOf(CommandDefinition command)
    {
        ArgumentNullException.ThrowIfNull(command);
        return command.TitleOverride ?? english[command.TitleKey];
    }

    public string? DescriptionOf(CommandDefinition command)
    {
        ArgumentNullException.ThrowIfNull(command);
        return english.Contains(command.DescriptionKey) ? english[command.DescriptionKey] : null;
    }

    public string? CategoryOf(CommandDefinition command)
    {
        ArgumentNullException.ThrowIfNull(command);
        return command.MenuPath?.Split('/', StringSplitOptions.RemoveEmptyEntries) is [var root, ..] ? english[$"menu.{root}"] : null;
    }
}
