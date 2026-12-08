using PulseOffice.Localization;
using PulseOffice.UI.Theming;

namespace PulseOffice.Desktop.Startup;

public sealed record StartupPreferences(ThemePreference Theme, UiLanguage Language);

public interface IStartupPreferencesReader
{
    StartupPreferences Read();
}

public sealed class SettingsFileStartupPreferences(ISettingsFileText settings, string themeKey, string languageKey) : IStartupPreferencesReader
{
    public SettingsFileStartupPreferences(string settingsFile, string themeKey, string languageKey)
        : this(new SettingsFileText(settingsFile), themeKey, languageKey)
    {
    }

    public StartupPreferences Read() => new(ThemeOf(settings.Read(themeKey)), LanguageOf(settings.Read(languageKey)));

    private static ThemePreference ThemeOf(string? code) => code switch
    {
        "light" => ThemePreference.Light,
        "dark" => ThemePreference.Dark,
        "highContrast" => ThemePreference.HighContrast,
        _ => ThemePreference.System,
    };

    private static UiLanguage LanguageOf(string? code) => code switch
    {
        "it" => UiLanguage.Italian,
        "en" => UiLanguage.English,
        "de" => UiLanguage.German,
        "es" => UiLanguage.Spanish,
        "fr" => UiLanguage.French,
        _ => UiLanguage.System,
    };
}
