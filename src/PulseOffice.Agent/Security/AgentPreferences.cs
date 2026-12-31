using PulseOffice.Settings;

namespace PulseOffice.Agent.Security;

public interface IAgentPreferences
{
    bool Enabled { get; }

    int Port { get; }

    AgentAccessLevel Level { get; }

    event EventHandler? Changed;
}

public sealed class AgentPreferences : IAgentPreferences
{
    private readonly ISettingsService _settings;

    public AgentPreferences(ISettingsService settings)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _settings.Changed += (_, args) =>
        {
            if (args.Key is AgentSettingKeys.Enabled or AgentSettingKeys.Port or AgentSettingKeys.Level)
                Changed?.Invoke(this, EventArgs.Empty);
        };
    }

    public bool Enabled => _settings.Get<bool>(AgentSettingKeys.Enabled);

    public int Port => Convert.ToInt32(_settings.Get<object>(AgentSettingKeys.Port), System.Globalization.CultureInfo.InvariantCulture);

    public AgentAccessLevel Level => _settings.Get<string>(AgentSettingKeys.Level) switch
    {
        "files" => AgentAccessLevel.Files,
        "edit" => AgentAccessLevel.Edit,
        _ => AgentAccessLevel.Read,
    };

    public event EventHandler? Changed;
}
