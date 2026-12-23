namespace PulseOffice.Agent.Security;

public static class AgentLevelRefusal
{
    public static string For(string subject, AgentAccessLevel needed, AgentAccessLevel allowed) =>
        $"{subject} needs the level '{Shown(needed)}', but PulseOffice allows only '{Shown(allowed)}'. " +
        "The user can raise it in Settings > AI agent > What the agent may do.";

    private static string Shown(AgentAccessLevel level) => level switch
    {
        AgentAccessLevel.Read => "Read only",
        AgentAccessLevel.Edit => "Read and edit",
        _ => "Edit, files and network",
    };
}
