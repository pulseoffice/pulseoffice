using PulseOffice.Localization;
using PulseOffice.Localization.Languages;
using PulseOffice.UI.Theming;

namespace PulseOffice.Desktop.Startup;

public sealed record StartupPreferences(ThemePreference Theme, UiLanguage Language);

public interface IStartupPreferencesReader
{
    StartupPreferences Read();
}

public sealed class SettingsFileStartupPreferences(ISettingsFileText settings, IInterfaceLanguages languages, string themeKey, string languageKey) : IStartupPreferencesReader
{
    public SettingsFileStartupPreferences(string settingsFile, string themeKey, string languageKey)
        : this(new SettingsFileText(settingsFile), new InterfaceLanguages(), themeKey, languageKey)
    {
    }

    public StartupPreferences Read() => new(ThemeOf(settings.Read(themeKey)), languages.FromSetting(settings.Read(languageKey)));

    private static ThemePreference ThemeOf(string? code) => code switch
    {
        "light" => ThemePreference.Light,
        "dark" => ThemePreference.Dark,
        "highContrast" => ThemePreference.HighContrast,
        _ => ThemePreference.System,
    };
}
