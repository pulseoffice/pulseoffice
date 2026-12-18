using PulseOffice.Settings;
using PulseOffice.Text.Spelling;

namespace PulseOffice.UI.Controls.Spelling;

public sealed class AutoSpellSettingDefinitions : ISettingsProvider
{
    public const string Automatic = "proofing.spelling.automatic";

    public IEnumerable<SettingDefinition> GetSettings() =>
    [
        new()
        {
            Key = Automatic,
            Kind = SettingKind.Boolean,
            DefaultValue = true,
            Category = "language",
            Keywords = ["spelling", "spell check", "automatic", "underline", "proofing"],
        },
    ];
}

public sealed class SettingsAutoSpell : IAutoSpellSettings, IDisposable
{
    private readonly ISettingsService _settings;

    public SettingsAutoSpell(ISettingsService settings)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _settings.Changed += OnSettingChanged;
    }

    public bool Enabled
    {
        get => _settings.Get<bool>(AutoSpellSettingDefinitions.Automatic);
        set
        {
            if (Enabled == value) return;
            _settings.Set(AutoSpellSettingDefinitions.Automatic, value);
        }
    }

    public event EventHandler? Changed;

    public void Dispose() => _settings.Changed -= OnSettingChanged;

    private void OnSettingChanged(object? sender, SettingChangedEventArgs e)
    {
        if (e.Key == AutoSpellSettingDefinitions.Automatic) Changed?.Invoke(this, EventArgs.Empty);
    }
}
