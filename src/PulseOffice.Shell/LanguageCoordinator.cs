using Microsoft.Extensions.Logging;
using PulseOffice.Localization;
using PulseOffice.Localization.Languages;
using PulseOffice.Settings;

namespace PulseOffice.Shell;

public sealed class LanguageCoordinator : IDisposable
{
    private readonly ISettingsService _settings;
    private readonly ITextCatalog _texts;
    private readonly IInterfaceLanguages _languages;
    private readonly ILogger<LanguageCoordinator> _logger;

    public LanguageCoordinator(
        ISettingsService settings, ITextCatalog texts, IInterfaceLanguages languages, ILogger<LanguageCoordinator> logger)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _texts = texts ?? throw new ArgumentNullException(nameof(texts));
        _languages = languages ?? throw new ArgumentNullException(nameof(languages));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));

        Apply();
        _settings.Changed += OnSettingChanged;
    }

    private void OnSettingChanged(object? sender, SettingChangedEventArgs e)
    {
        if (e.Key == ShellSettingKeys.Language) Apply();
    }

    private void Apply()
    {
        var chosen = _languages.FromSetting(_settings.Get<string>(ShellSettingKeys.Language));
        _texts.Use(chosen);

        _logger.LogInformation(
            "Interface language: {Language} (setting: {Setting}, system culture: {Culture})",
            _texts.Language, chosen, System.Globalization.CultureInfo.CurrentUICulture.Name);
    }

    public void Dispose() => _settings.Changed -= OnSettingChanged;
}
