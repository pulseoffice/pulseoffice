using System.Text.Json;
using PulseOffice.Localization;
using PulseOffice.UI.Theming;

namespace PulseOffice.Desktop.Startup;

public sealed record StartupPreferences(ThemePreference Theme, UiLanguage Language);

public interface IStartupPreferencesReader
{
    StartupPreferences Read();
}

public sealed class SettingsFileStartupPreferences(string settingsFile, string themeKey, string languageKey) : IStartupPreferencesReader
{
    public StartupPreferences Read()
    {
        try
        {
            if (!File.Exists(settingsFile)) return Defaults;
            using var stream = File.OpenRead(settingsFile);
            using var document = JsonDocument.Parse(stream);
            if (document.RootElement.ValueKind != JsonValueKind.Object) return Defaults;
            return new StartupPreferences(
                ThemeOf(Text(document.RootElement, themeKey)),
                LanguageOf(Text(document.RootElement, languageKey)));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return Defaults;
        }
    }

    private static StartupPreferences Defaults => new(ThemePreference.System, UiLanguage.System);

    private static string? Text(JsonElement root, string key) =>
        root.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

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
