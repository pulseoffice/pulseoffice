using System.Text.Json;

namespace PulseOffice.Desktop.Startup;

public interface ISettingsFileText
{
    string? Read(string key);
}

public sealed class SettingsFileText(string settingsFile) : ISettingsFileText
{
    public string? Read(string key)
    {
        try
        {
            if (!File.Exists(settingsFile)) return null;
            using var stream = File.OpenRead(settingsFile);
            using var document = JsonDocument.Parse(stream);
            return document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty(key, out var value)
                && value.ValueKind == JsonValueKind.String
                ? value.GetString()
                : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }
}
