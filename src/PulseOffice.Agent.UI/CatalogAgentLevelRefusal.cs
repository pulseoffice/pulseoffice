using PulseOffice.Agent.Security;
using PulseOffice.Localization;

namespace PulseOffice.Agent.UI;

public sealed class CatalogAgentLevelRefusal(ITextCatalog texts) : IAgentLevelRefusal
{
    public string For(string subject, AgentAccessLevel needed, AgentAccessLevel allowed) =>
        $"{subject} needs the level '{Shown(needed)}', but PulseOffice allows only '{Shown(allowed)}'. " +
        $"The user can raise it in {texts["dialog.settings.title"]} > {texts["settingCategory.agent"]} > {texts["setting.agent.level.title"]}.";

    private string Shown(AgentAccessLevel level) => texts[level switch
    {
        AgentAccessLevel.Read => "setting.agent.level.choice.read",
        AgentAccessLevel.Edit => "setting.agent.level.choice.edit",
        _ => "setting.agent.level.choice.files",
    }];
}
