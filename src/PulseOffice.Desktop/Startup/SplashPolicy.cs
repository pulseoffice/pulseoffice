namespace PulseOffice.Desktop.Startup;

public sealed class SplashPolicy(string? setting)
{
    public const string Variable = "PULSEOFFICE_SPLASH";

    public bool Shows => setting?.Trim().ToLowerInvariant() is not ("0" or "off" or "false" or "no");
}
