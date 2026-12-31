namespace PulseOffice.Settings;

public static class AgentSettingKeys
{
    public const string Enabled = "agent.enabled";
    public const string Port = "agent.port";
    public const string Level = "agent.level";
    public const string Connection = "agent.connection";
}

public sealed class AgentSettings : ISettingsProvider
{
    public const int DefaultPort = 47820;

    public IEnumerable<SettingDefinition> GetSettings() =>
    [
        new()
        {
            Key = AgentSettingKeys.Enabled,
            Kind = SettingKind.Boolean,
            DefaultValue = false,
            Category = "agent",
            Keywords = ["mcp", "ai", "claude"],
        },
        new()
        {
            Key = AgentSettingKeys.Level,
            Kind = SettingKind.Choice,
            DefaultValue = "read",
            Category = "agent",
            Choices = [new SettingChoice("read"), new SettingChoice("edit"), new SettingChoice("files")],
        },
        new()
        {
            Key = AgentSettingKeys.Port,
            Kind = SettingKind.Integer,
            DefaultValue = DefaultPort,
            Minimum = 1024,
            Maximum = 65535,
            Category = "agent",
            IsAdvanced = true,
        },
        new()
        {
            Key = AgentSettingKeys.Connection,
            Kind = SettingKind.Text,
            DefaultValue = string.Empty,
            Category = "agent",
        },
    ];
}
