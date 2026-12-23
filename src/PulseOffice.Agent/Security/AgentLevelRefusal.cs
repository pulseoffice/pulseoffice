namespace PulseOffice.Agent.Security;

public interface IAgentLevelRefusal
{
    string For(string subject, AgentAccessLevel needed, AgentAccessLevel allowed);
}
